using System.Collections.Generic;
using NUnit.Framework;
using Traits;

public class TraitRuntimeTests
{
    [Test]
    public void WarmupKeepsItsOriginalEndAndCooldown()
    {
        var state = new TraitRuntimeState();
        void Maintain(long now) => state.Resolve(now, 2, 0, 0, false, true, false, false, false, false, () => 1);
        Maintain(1000);
        Maintain(3000);
        Assert.That(state.warmUntil, Is.EqualTo(17000));
        Assert.That(state.Bonus(16999, 3), Is.EqualTo(9.9).Within(0.0001));
        Assert.That(state.Bonus(17000, 3), Is.Zero);
        state.Reset();
        Assert.That(state.warmReadyAt, Is.EqualTo(47000));
        Maintain(46999);
        Assert.That(state.Bonus(46999, 2), Is.Zero);
        Maintain(47000);
        Assert.That(state.Bonus(47000, 2), Is.EqualTo(6.6).Within(0.0001));
    }

    [Test]
    public void FlowEndsAfterUsingMaximumAndSameWeaponKeepsItsState()
    {
        var state = new TraitRuntimeState();
        state.SelectTarget("first");
        void Succeed(double roll) => state.Resolve(0, 0, 4, 0, true, false, false, false, false, false, () => roll);
        Succeed(0.399);
        state.SelectTarget("first");
        Succeed(1);
        Succeed(1);
        Succeed(1);
        Assert.That(state.Bonus(0, 0), Is.EqualTo(12));
        Succeed(0);
        Assert.That(state.flow, Is.Zero);
        Succeed(0);
        state.SelectTarget("second");
        Assert.That(state.flow, Is.Zero);
    }

    [Test]
    public void EchoAndAwakeningHaveIndependentBoundaries()
    {
        var state = new TraitRuntimeState();
        state.SelectTarget("weapon");
        state.Resolve(0, 0, 0, 3, false, false, true, false, false, false, () => 1);
        Assert.That(state.echoes, Is.EqualTo(3));
        for (int i = 0; i < 3; i++)
            state.Resolve(0, 0, 0, 3, false, true, false, false, true, false, () => 1);
        Assert.That(state.awakened, Is.True);
        Assert.That(state.echoes, Is.Zero);
        state.Resolve(0, 0, 0, 3, false, false, true, false, false, false, () => 1);
        Assert.That(state.echoes, Is.EqualTo(3));
        state.Resolve(0, 0, 0, 3, true, false, false, false, true, true, () => 1);
        Assert.That(state.echoes, Is.EqualTo(3));
        Assert.That(state.awakened, Is.False);
    }

    [Test]
    public void FractionsSurviveUntilActualResurrection()
    {
        var soul = new SoulWeaponState();
        soul.Bind("bound");
        Assert.That(soul.Absorb("other", 2, 2, 1, 3), Is.False);
        soul.waiting = true;
        Assert.That(soul.Absorb("bound", 2, 2, 1, 3), Is.False);
        Assert.That(soul.Absorb("common", 0, 2, 1, 3), Is.False);
        Assert.That(soul.Absorb("other", 2, 2, 1, 3), Is.False);
        var restored = soul.Copy();
        Assert.That(restored.units, Is.EqualTo(8));
        restored.revivals = 9;
        Assert.That(restored.Absorb("other", 2, 2, 1, 3), Is.True);
        Assert.That(restored.units, Is.Zero);
        Assert.That(restored.protection, Is.EqualTo(9));
        Assert.That(restored.Evolved, Is.True);
        Assert.That(restored.IsBound("bound"), Is.True);
        Assert.That(soul.revivals, Is.Zero);
    }
}
