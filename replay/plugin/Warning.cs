using SpiritIslandReplay.History;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpiritIslandReplay
{
    /// <summary>
    /// A triangle with an exclamation mark, on a game that cannot be watched again (red) or not quite as it was (yellow). While the pointer is on it,
    /// it says why. A click goes to what it lies on.
    /// </summary>
    internal sealed class Warning : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float Wide = 330f, Edge = 9f, Letters = 15f;
        private static readonly Color Yellow = new Color32(255, 200, 45, 255), Red = new Color32(230, 52, 40, 255), Dark = new Color32(40, 24, 12, 255), Pale = new Color32(255, 246, 226, 255);

        private Image sign;
        private string text;
        private GameObject tip;

        /// <summary>at: of its middle, from that corner of the parent.</summary>
        public static Warning Create(Transform parent, Vector2 corner, Vector2 at, float size)
        {
            var box = Ui.Box(parent, "Warning", corner, at, new Vector2(size, size)); box.pivot = new Vector2(0.5f, 0.5f);
            box.gameObject.layer = parent.gameObject.layer;
            var w = box.gameObject.AddComponent<Warning>();
            // the dark one behind shows through the mark, and is the edge
            var back = box.gameObject.AddComponent<Image>(); back.sprite = Ui.Triangle; back.color = Dark;
            var front = Ui.Fill(box, "Sign"); front.offsetMin = new Vector2(size * 0.09f, size * 0.07f); front.offsetMax = new Vector2(-size * 0.09f, -size * 0.11f); front.gameObject.layer = box.gameObject.layer;
            w.sign = front.gameObject.AddComponent<Image>(); w.sign.sprite = Ui.Warning; w.sign.raycastTarget = false;
            return w;
        }

        public void Show(Limit limit, string why)
        {
            text = why;
            sign.color = limit == Limit.All ? Red : Yellow;
            gameObject.SetActive(limit != Limit.None);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            Hide();
            var canvas = Ui.Canvas(null, "Replay Warning", 40);
            tip = canvas.gameObject;
            var box = Ui.Box(canvas, "Box", Vector2.zero, Vector2.zero, Vector2.zero);
            Ui.Paint(box, null, Pale).raycastTarget = false;
            var inner = Ui.Fill(box, "Inner"); inner.offsetMin = Vector2.one; inner.offsetMax = -Vector2.one;
            Ui.Paint(inner, null, Dark).raycastTarget = false;
            var words = Ui.Fill(inner, "Text"); words.offsetMin = new Vector2(Edge, Edge); words.offsetMax = -words.offsetMin;
            var label = Ui.Label(words, text, Letters, TextAlignmentOptions.TopLeft);
            label.color = Pale; label.enableWordWrapping = true;
            var needs = label.GetPreferredValues(Wide - 2f * Edge, Mathf.Infinity);
            var size = box.sizeDelta = new Vector2(Mathf.Ceil(Mathf.Min(needs.x, Wide - 2f * Edge)) + 2f * Edge + 4f, Mathf.Ceil(needs.y) + 2f * Edge + 2f);
            // below the pointer and to its right, or where there is room
            UnityEngine.Canvas.ForceUpdateCanvases();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, e.position, null, out var at);
            var room = canvas.rect; at -= room.min;
            float left = Mathf.Clamp(at.x + 14f, 4f, room.width - size.x - 4f), below = at.y - 18f - size.y;
            box.anchoredPosition = new Vector2(left, below >= 4f ? below : Mathf.Min(at.y + 14f, room.height - size.y - 4f));
        }

        public void OnPointerExit(PointerEventData e) => Hide();
        private void OnDisable() => Hide();                                  // it was scrolled away, or the screen was left

        private void Hide()
        {
            if (tip != null) Destroy(tip);
            tip = null;
        }
    }
}
