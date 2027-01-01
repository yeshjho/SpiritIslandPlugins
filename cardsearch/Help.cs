// What the question mark beside the bar shows: how to search.
using System.Linq;
using TMPro;
using UnityEngine;

namespace SpiritIslandCardSearch
{
    internal sealed class Help
    {
        private const float Width = 780, Head = 112, Line = 20.5f, Gap = 6.5f, Edge = 20;
        private readonly GameObject panel, around;
        public bool Open => panel.activeSelf;

        /// <summary>place: the bar, and how far from its middle the help is. A press anywhere else closes it; the bar and what is beside it stay in reach.</summary>
        public Help(RectTransform place, float middle, TMP_FontAsset font, TMP_FontAsset small, bool korean, Condition[] conditions)
        {
            var everywhere = Ui.New("Around", place); everywhere.SetAsFirstSibling(); everywhere.sizeDelta = new Vector2(6000, 6000); Ui.Press(everywhere, null, Close); Ui.Paint(everywhere, new Color(0, 0, 0, 0)); around = everywhere.gameObject;

            var edge = Ui.New("Help", place); edge.anchorMin = edge.anchorMax = new Vector2(.5f, 0); edge.pivot = new Vector2(.5f, 1); edge.anchoredPosition = new Vector2(middle, -9); Ui.Paint(edge, Ui.Gold); Ui.Press(edge, null, Close); panel = edge.gameObject;
            var paper = Ui.New("Paper", edge); Ui.Fill(paper, 1.5f, 1.5f); Ui.Paint(paper, new Color(.13f, .09f, .06f, .985f)).raycastTarget = false;
            float y = 14; Put(paper, font, 21, Ui.Bright, Edge, y, Width - 2 * Edge, 28).text = korean ? "검색 사용법" : "How to search"; y += 36;
            foreach (var part in Usage.Of(korean, conditions))
            {
                Put(paper, small, 15, Ui.Bright, Edge, y, Head - 8, Line).text = part[0];
                foreach (var line in part.Skip(1)) { Put(paper, small, 15, Ui.Light, Edge + Head, y, Width - 2 * Edge - Head, Line).text = line.Replace("[", "<color=#F0CE86>").Replace("]", "</color>"); y += Line; }
                y += Gap;
            }
            Put(paper, small, 13, Ui.Dim, Edge, y + 2, Width - 2 * Edge, 18, TextAlignmentOptions.Right).text = korean ? "아무 곳이나 누르면 닫힙니다." : "Press anywhere to close.";
            edge.sizeDelta = new Vector2(Width, y + 30); Close();
        }

        private static TextMeshProUGUI Put(RectTransform paper, TMP_FontAsset font, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions how = TextAlignmentOptions.Left)
        {
            var label = Ui.Text(Ui.New("Line", paper), font, size, color, how); Ui.At((RectTransform)label.transform, x, y, w, h); return label;
        }

        public void Toggle() { if (Open) Close(); else { panel.SetActive(true); around.SetActive(true); } }
        public void Close() { panel.SetActive(false); around.SetActive(false); }
    }
}
