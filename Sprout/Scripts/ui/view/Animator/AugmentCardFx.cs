using Game.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.View
{
    [global::System.Serializable]
    public class AugmentFxTextures
    {
        public Shader shader;
        public TextAsset tracks;
        public Texture silver, gold, prismatic;
        public Texture frost, slice2;
        public Texture halo, optics, flare, spark, ramp, prism, amber, flames, vertical, ring, diagonal, mask, slice, wind;

        [global::System.NonSerialized] AugmentTracks _data;
        internal AugmentTracks.Tier Get(AugmentRarity tier)
        {
            _data ??= JsonUtility.FromJson<AugmentTracks>(tracks.text);
            return _data.tiers[(int)tier];
        }

        internal Material CreateMaterial()
        {
            var mat = new Material(shader);
            mat.SetTexture("_halo", halo);
            mat.SetTexture("_optics", optics);
            mat.SetTexture("_flare", flare);
            mat.SetTexture("_spark", spark);
            mat.SetTexture("_ramp", ramp);
            mat.SetTexture("_slice2", slice2);
            mat.SetTexture("_flames", flames);
            mat.SetTexture("_vertical", vertical);
            mat.SetTexture("_ring", ring);
            mat.SetTexture("_diagonal", diagonal);
            mat.SetTexture("_mask", mask);
            mat.SetTexture("_slice", slice);
            mat.SetTexture("_wind", wind);
            return mat;
        }
    }

    internal sealed class AugmentCardFx
    {
        readonly Image _back;
        readonly CanvasGroup _face;
        readonly CanvasGroup _root;
        readonly AugmentEmitterGraphic _overlay;
        readonly Material _mat;
        readonly AugmentFxTextures _textures;
        readonly int _index;
        readonly AugmentCardView _view;
        float _hover, _hoverAge;
        bool _inside;
        public float Duration { get; private set; }

        public AugmentCardFx(AugmentCardAnimator card, AugmentFxTextures textures, int index)
        {
            _textures = textures;
            _view = card.GetComponent<AugmentCardView>();
            _index = index;
            _back = card.GetComponent<Image>();
            _root = card.GetComponent<CanvasGroup>();
            var button = card.GetComponentInChildren<Button>(true);
            button.transition = Selectable.Transition.None;
            _face = button.GetComponent<CanvasGroup>();
            if (!_face) _face = button.gameObject.AddComponent<CanvasGroup>();

            var go = new GameObject("Card emitters", typeof(RectTransform), typeof(CanvasRenderer), typeof(AugmentEmitterGraphic));
            go.layer = card.gameObject.layer;
            _overlay = go.GetComponent<AugmentEmitterGraphic>();
            _overlay.raycastTarget = false;
            var rt = _overlay.rectTransform;
            rt.SetParent(card.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _mat = textures.CreateMaterial();
            _overlay.material = _mat;
        }

        public void Begin(AugmentRarity rarity)
        {
            _inside = false;
            _hover = _hoverAge = 0;
            _root.alpha = 1;
            _mat.SetTexture("_sheen", rarity == AugmentRarity.Gold ? _textures.gold :
                rarity == AugmentRarity.Prismatic ? _textures.prismatic : _textures.silver);
            _mat.SetFloat("_Tier", (int)rarity);
            _mat.SetTexture("_gradient", rarity == AugmentRarity.Gold ? _textures.amber :
                rarity == AugmentRarity.Prismatic ? _textures.prism : _textures.frost);
            var tier = _textures.Get(rarity);
            Duration = tier.tail;
            _overlay.Bind(tier, _index);
            Render(0, 0, -1, false);
        }

        public void Render(float age, float dt, float exit, bool picked)
        {
            bool inside = exit < 0 && _view.IsHovered;
            if (inside && !_inside) _hoverAge = 0;
            _inside = inside;
            _hoverAge += dt;
            _hover = Mathf.MoveTowards(_hover, inside ? 1 : 0, dt / (inside ? .08f : .15f));
            _overlay.Sample(age, _hoverAge, _hover, picked ? exit : -1, out float frame, out float background);
            float fade = Mathf.SmoothStep(0, 1, exit / (picked ? .23f : .18f));
            _face.alpha = frame * (1 - fade);
            _back.color = new Color(1, 1, 1, background * (1 - fade));
            _root.alpha = 1 - Mathf.SmoothStep(0, 1, picked ? (exit - Duration + .17f) / .17f : exit / .25f);
        }

        public void Dispose() => Object.Destroy(_mat);
    }
}
