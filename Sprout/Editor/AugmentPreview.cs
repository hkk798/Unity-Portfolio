using Game.Model;
using Game.UI.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Editor-only preview. The panel is never registered with UIManager or the event bus.
public static class AugmentPreview
{
    const string Menu = "Tools/强化卡动效/显示或关闭三品质预览";
    const string Path = "Assets/Scripts/ui/prefab/AugmentPanel.prefab";
    static Canvas _preview;

    [MenuItem(Menu, true)]
    static bool CanToggle() => Application.isPlaying;

    [MenuItem(Menu)]
    static void Toggle()
    {
        if (_preview)
        {
            Object.Destroy(_preview.gameObject);
            _preview = null;
            return;
        }

        _preview = new GameObject("Augment preview", typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster)).GetComponent<Canvas>();
        _preview.renderMode = RenderMode.ScreenSpaceOverlay;
        _preview.sortingOrder = 32000;
        var scaler = _preview.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        Spawn(_preview);
    }

    public static AugmentCardsShowAnimator Spawn(Canvas canvas)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        var panel = Object.Instantiate(prefab, canvas.transform, false);
        var group = panel.GetComponentInChildren<AugmentCardsShowAnimator>();
        var cards = group.GetComponentsInChildren<AugmentCardView>(true);
        var catalog = AugmentCatalog.CreateDefault();
        string[] ids = { "atk_flat", "crit_up", "glass_cannon" };
        for (int i = 0; i < ids.Length; i++)
        {
            int index = i;
            var data = System.Array.Find(catalog, entry => entry.Id == ids[index]);
            cards[index].Bind(data, null, _ => group.PlaySelection(index, group.PlayShow));
            group.SetRarity(index, data.Rarity);
        }
        group.PlayShow();
        return group;
    }
}