using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Small helpers for the health/stamina bars and menus.</summary>
    public static class UIHelpers
    {
        public static Slider CreateBar(Transform parent, Color color, float width, float height, Vector2 anchoredPos)
        {
            var go = new GameObject("Bar_" + color.GetHashCode(), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.55f);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = anchoredPos;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = color;
            var frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);

            var slider = go.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.targetGraphic = fillImg;
            slider.fillRect = frt;
            slider.handleRect = null;
            slider.interactable = false;
            return slider;
        }

        public static void SetGreen(Slider slider, Color c)
        {
            if (slider == null) return;
            if (slider.targetGraphic != null) slider.targetGraphic.color = c;
        }
    }
}
