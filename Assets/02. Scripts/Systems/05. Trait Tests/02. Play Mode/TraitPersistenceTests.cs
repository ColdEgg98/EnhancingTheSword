using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Traits;
using UnityEngine;
using UnityEngine.TestTools;

public class TraitPersistenceTests : TraitGameFixture
{
    [Test]
    public void FeatureAchievementRetainsExistingUnlockAndAwardsPointsExactlyOnce()
    {
        Assert.That(LoadSlot(), Is.True);
        var achievement = Achievement("existing unlock", 2);
        var condition = Enum.Parse(Type("ConditionType"), "AchieveCode");
        SetProperty(achievement, "ConditionType", condition);
        SetProperty(achievement, "ConditionValue", 42L);
        SetProperty(achievement, "RewardType", Enum.Parse(Type("RewardType"), "UnlockFeature"));
        var matching = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Achievement")));
        matching.Add(achievement);
        ((IDictionary)Field(Game, "AchieveByCondition")).Add(condition, matching);

        SetProperty(Service, "DeferAutomaticSaves", true);
        var manager = Field(Game, "achievementManager");
        Call(manager, "CheckAchievement", condition, 42L);
        Call(manager, "CheckAchievement", condition, 42L);
        Assert.That(Property(Field(Field(Game, "userDataManager"), "featureCode"), "Value"), Is.EqualTo(42));
        Assert.That((IList)Field(Field(Game, "currentData"), "myAchievementRefs"), Has.Count.EqualTo(1));
        var queuedPresentation = (IList)Field(Service, "pendingPresentations");
        Assert.That(queuedPresentation, Has.Count.EqualTo(1));
        // This fixture uses an isolated GameManager with no achievement panel.
        queuedPresentation.Clear();
        SetProperty(Service, "DeferAutomaticSaves", false);
        Assert.That(Call(Service, "SaveCurrentGame"), Is.True);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Earned, Is.EqualTo(2));
        Call(manager, "CheckAchievement", condition, 42L);
        Assert.That(Progress.Earned, Is.EqualTo(2));
    }

    [Test]
    public void LegacyBackfillIsSlotScopedAndDoesNotReplayExistingRewards()
    {
        File.WriteAllText(Path.Combine(DirectoryPath, "User Data0.json"),
            "{\"previewData\":{\"isUsed\":true,\"goldRef\":1000},\"myAchievementRefs\":[\"earned\",\"zero\"]}");
        Achievement("earned", 3);
        Achievement("zero", 0);
        Achievement("not achieved", 7);

        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Earned, Is.Zero);
        var definitions = Field(Game, "allOfAchivementDictionary");
        Assert.That(Call(Service, "BackfillAchievements", definitions), Is.EqualTo(true));
        Assert.That(Progress.Earned, Is.EqualTo(3));
        Assert.That(Gold.Value, Is.EqualTo(1000));

        Assert.That(LoadSlot(1), Is.True);
        Assert.That(Progress.Earned, Is.Zero);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Service, "BackfillAchievements", definitions), Is.EqualTo(true));
        Assert.That(Progress.PaidIds, Is.EquivalentTo(new[] { "earned" }));
        Assert.That(Progress.Earned, Is.EqualTo(3));
    }

    [Test]
    public void TransientAwardsAreNotPublishedUntilSavedAndRetryDoesNotDoublePay()
    {
        LoadAndFund();
        var achievement = Achievement("new", 3);
        Assert.That(Call(Service, "QueueAward", achievement), Is.EqualTo(3));
        Assert.That(Call(Service, "QueueAward", achievement), Is.EqualTo(0));
        ReplaceSaveWriter((_, _) => throw new IOException("triggered"));
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(false));
        Assert.That(Progress.Earned, Is.EqualTo(7));
        ReplaceSaveWriter(Write);
        Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(true));
        Assert.That(Progress.Earned, Is.EqualTo(10));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Earned, Is.EqualTo(10));
        Assert.That(Progress.WasPaid("new"), Is.True);
    }

    [Test]
    public void ResetPreservesDraftAndBothCommittedValuesAcrossFailure()
    {
        LoadAndFund();
        var initial = Edit();
        initial.TryInvest("cost", Progress);
        Assert.That(Apply(initial), Is.True);
        var reset = Edit();
        reset.BeginReset();
        reset.TryInvest("sell", Progress);

        Gold.Value = 20;
        Assert.That(Apply(reset), Is.False);
        Assert.That(reset.Rank("sell"), Is.EqualTo(1));
        Assert.That(Progress.Ranks["cost"], Is.EqualTo(1));

        Gold.Value = 1000;
        ReplaceSaveWriter((_, _) => throw new IOException("triggered"));
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Assert.That(Apply(reset), Is.False);
        Assert.That(Gold.Value, Is.EqualTo(1000));
        Assert.That(Progress.Ranks["cost"], Is.EqualTo(1));

        ReplaceSaveWriter(Write);
        Assert.That(Apply(reset), Is.True);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Gold.Value, Is.EqualTo(900));
        Assert.That(Progress.Ranks["sell"], Is.EqualTo(1));
        Assert.That(Progress.Earned, Is.EqualTo(7));
        Assert.That(((TraitEffects)Property(Service, "Effects")).EnhancementCostRatio, Is.Zero);
    }

    [Test]
    public void CommittedSlotRepairsPreviewAndMalformedPrimaryRecoversBackup()
    {
        LoadAndFund();
        ReplaceSaveWriter((path, json) =>
        {
            if (Path.GetFileName(path) == "MetaData.json")
                throw new IOException("preview only");
            Write(path, json);
        });
        var edit = Edit();
        edit.TryInvest("cost", Progress);
        Gold.Value = 1200;
        LogAssert.Expect(LogType.Warning, new Regex("미리보기 갱신 실패"));
        Assert.That(Apply(edit), Is.True);
        ReplaceSaveWriter(Write);
        Assert.That(Field(Call(Save, "PreviewDataLoad", 0), "goldRef"), Is.EqualTo(1200L));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Spent, Is.EqualTo(1));

        File.WriteAllText(Path.Combine(DirectoryPath, "User Data0.json"), "broken");
        LogAssert.Expect(LogType.Warning, new Regex("백업을 복구"));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Earned, Is.EqualTo(7));
        Assert.That(Progress.Spent, Is.Zero);
        Assert.That(Gold.Value, Is.EqualTo(1000));
    }

    [Test]
    public void UnknownStoredTraitIsReportedAndPreservedAcrossOrdinarySave()
    {
        LoadAndFund();
        var slot = Path.Combine(DirectoryPath, "User Data0.json");
        var data = File.ReadAllText(slot).Replace("\"ranks\": []", "\"ranks\": [{\"id\":\"unknown\",\"rank\":1}]");
        File.WriteAllText(slot, data);
        LogAssert.Expect(LogType.Error, new Regex("유효하지 않은 저장 투자 ID: unknown"));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Property(Service, "CanEdit"), Is.EqualTo(false));
        Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(true));
        Assert.That(File.ReadAllText(slot), Does.Contain("\"unknown\""));
    }
}
