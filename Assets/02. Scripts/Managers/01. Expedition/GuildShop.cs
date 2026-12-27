using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Expedition.GuildState;

// Equipment uses the main shop list and the weapon box selection, summon and result views.
internal sealed class GuildShop : MonoBehaviour
{
    private static readonly Sprite[] icons = new Sprite[9];
    private WeaponBoxView boxes;
    private Button daily;
    private TextMeshProUGUI status;
    private GameManager game;
    private float nextRefresh;

    internal static Sprite Art(int index)
    {
        if (!icons[index])
        {
            var texture = Resources.Load<Texture2D>("Sprite/GuildIcons");
            float w = texture.width/3f, h = texture.height/3f;
            icons[index] = Sprite.Create(texture,new Rect(w*(index%3),h*(2-index/3),w,h),
                new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }
        return icons[index];
    }

    internal void Initialize(GameManager manager, RectTransform content)
    {
        game = manager;
        var font = content.GetComponentInChildren<TextMeshProUGUI>(true)?.font ?? TMP_Settings.defaultFontAsset;
        boxes = gameObject.AddComponent<WeaponBoxView>();
        var inventory = FindAnyObjectByType<InventoryPresenter>(FindObjectsInactive.Include);
        if (inventory) boxes.ConfigureStage(inventory.SummonStage);
        boxes.Initialize(game,GetComponentInParent<Canvas>().rootCanvas.transform,font,Refresh);
        for (int i=0;i<2;i++)
        {
            bool limited = i==1;
            var row=WeaponCodexLayout.Surface(limited?"Daily Equipment":"Equipment Boxes",content,WeaponCodexLayout.Panel).rectTransform;
            row.sizeDelta=new Vector2(575,125);
            row.SetAsFirstSibling();
            WeaponCodexLayout.Size(row,125);
            var art=WeaponCodexLayout.Surface("Box Icon",row,Color.white);
            art.sprite=Art(limited?6:5);
            art.preserveAspect=true;
            art.rectTransform.anchorMin=art.rectTransform.anchorMax=new Vector2(0,.5f);
            art.rectTransform.sizeDelta=new Vector2(88,88);
            art.rectTransform.anchoredPosition=new Vector2(54,0);
            var name=WeaponCodexLayout.Label("Equipment",row,font,limited?"오늘의 장비":"왕실 장비 상자",25);
            TraitScreen.Stretch(name.rectTransform,108,177,8,57);
            var cost=WeaponCodexLayout.Label("Cost",row,font,limited?"하루 1회 · 1,000 G":"개당 25,000 G",21);
            TraitScreen.Stretch(cost.rectTransform,108,177,58,10);
            var button=WeaponCodexLayout.Button("구매",row,font,()=>boxes.OpenEquipment(limited),out var label);
            label.fontSizeMax=24;
            var rect=(RectTransform)button.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,0);
            rect.sizeDelta=new Vector2(153,56);
            rect.anchoredPosition=new Vector2(-12,12);
            if (limited) { daily=button; status=label; }
        }
        Refresh();
    }

    void Update()
    {
        if (daily && daily.gameObject.activeInHierarchy && Time.unscaledTime >= nextRefresh) Refresh();
    }

    void Refresh()
    {
        nextRefresh=Time.unscaledTime+1;
        if (!daily || game.currentData?.guild == null) return;
        daily.interactable = game.currentData.guild.daily < Day;
        status.text=daily.interactable?"구매":"구매 완료";
    }
}
