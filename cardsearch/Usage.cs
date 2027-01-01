// How to search, in words: one text for each of the three tabs and one for the decks in a game, in Korean and in English.
using System.Linq;

namespace SpiritIslandCardSearch
{
    internal static class Usage
    {
        /// <summary>For each part its head and its lines. In [ ]: what can be typed.</summary>
        public static string[][] Of(bool korean, Condition[] conditions)
        {
            bool deck = conditions == Condition.OfDecks, powers = conditions == Condition.OfPowers || deck, spirits = conditions == Condition.OfSpirits;
            if (korean) return new[]
            {
                spirits ? new[] { "찾는 곳", "정령과 양상의 이름, 특수 규칙, 내재 능력, 고유 능력 카드에서 찾습니다.", "이름과 제목에서 찾은 것이 먼저 나옵니다.", "본문의 아이콘은 이름으로 찾습니다. (예: [다한], [방어])" }
                    : new[] { "찾는 곳", (deck ? "이 창에 있는 " : "") + "카드의 제목과 본문에서 찾습니다. 제목에서 찾은 카드가 먼저 나옵니다.", "본문의 아이콘은 이름으로 찾습니다. (예: [다한], [공포], " + (powers ? "[방어])" : "[도시])") },
                spirits ? new[] { "양상", "검색하면 양상도 따로 한 칸으로 나옵니다. 체크박스를 켜면 검색하지 않아도 나옵니다.", "누르면 그 양상이 적용된 정령이 열립니다." } : null,
                new[] { "틀린 글자", "띄어쓰기나 글자가 조금 틀려도, 낱말의 순서가 달라도 찾습니다. (예: " + (deck ? "[미지유혹], [유혹 미지]" : powers ? "[황금유혹], [유혹 황금]" : spirits ? "[신속한일격], [번게]" : "[다한습격], [습격 다한]") + ")" },
                new[] { "초성", (spirits ? "이름과 제목은" : "제목은") + " 초성으로도 찾습니다. (예: " + (deck ? "[ㅁㅈㅇㅇㅎ]" : powers ? "[ㅎㄱㅇㅇㅎ]" : spirits ? "[ㅂㄱㅇ]" : "[ㄷㅎㅇㅅㄱ]") + ")" },
                new[] { "한/영 키", "한/영 키를 잘못 두고 입력해도 찾습니다. (예: [ekgks]로 [다한] 찾기)" },
                new[] { "조건", "검색 바를 누르면 나오는 목록에서 고르거나 직접 입력합니다.",
                    deck ? "[원소:불]   [속도:빠름]   [비용:3이하]   [사거리:성소]   [대상:다한]" : powers ? "[원소:불]   [속도:빠름]   [비용:3]   [비용:2이하]   [사거리:성소]   [대상:침략자없음]" : spirits ? "[복잡도:낮음]   [종류:양상]   [확장:자연의화신]" : "[종류:공포]   [종류:이벤트]   [확장:찢긴땅]",
                    "검색어와 함께 쓸 수 있습니다. (예: " + (powers ? "[원소:불 다한]" : spirits ? "[복잡도:낮음 방어]" : "[종류:공포 도시]") + ")" },
                powers ? new[] { "여러 조건", "[원소:불 원소:물]   불과 물이 다 있는 카드", "[원소:불,물]   불이나 물이 있는 카드", "[-원소:불]   불이 없는 카드" }
                    : spirits ? new[] { "여러 조건", "[복잡도:낮음 확장:기본게임]   둘 다 맞는 정령", "[복잡도:낮음,보통]   하나라도 맞는 정령", "[-확장:기본게임]   기본 게임에 없는 정령" }
                    : new[] { "여러 조건", "[종류:공포 확장:찢긴땅]   둘 다 맞는 카드", "[종류:공포,이벤트]   하나라도 맞는 카드", "[-종류:오염]   오염 카드를 뺀 나머지" },
                new[] { "Tab 키", "목록에서 금색으로 표시된 것을 넣습니다." },
                deck ? new[] { "찾은 수", "검색 바 오른쪽의 24/100장은 이 창의 카드 100장 가운데 24장을 찾았다는 뜻입니다." } : null,
                powers && !deck ? new[] { "작은 글씨", "카드 아래의 작은 글씨는 검색어를 찾은 곳입니다.", "고유 능력 카드와 내재 능력은 어느 정령의 것인지도 나옵니다." } : new[] { "작은 글씨", (spirits ? "칸" : "카드") + " 아래의 작은 글씨는 검색어를 찾은 곳입니다." },
                deck ? new[] { "다른 더미", "제목으로 찾는 카드가 이 창에 없고 다른 덱이나 버린 카드 더미에 있으면 알려 줍니다.", "안내를 누르면 그 창이 열립니다." } : null,
                powers && !deck ? new[] { "체크박스", "켜면 고유 능력 카드와 내재 능력도 목록에 나오고, 검색도 됩니다." } : null,
                deck ? null : new[] { "확장팩", "오른쪽 위의 버튼으로 확장팩을 고르면 그 안에서만 찾습니다." },
                new[] { "esc 키", "검색 바에서 나옵니다. 한 번 더 누르면 " + (deck ? "창이 닫힙니다." : "카드 도감에서 나갑니다.") }
            }.Where(p => p != null).ToArray();
            return new[]
            {
                spirits ? new[] { "Where", "Names of spirits and aspects, special rules, innate powers and unique power cards.", "What is found in a name or a title comes first.", "Icons are found by their names. (try: [dahan], [defend])" }
                    : new[] { "Where", "Titles and texts of the cards" + (deck ? " in this window" : "") + ". What is found in a title comes first.", "Icons are found by their names. (try: [dahan], [fear], " + (powers ? "[defend])" : "[city])") },
                spirits ? new[] { "Aspects", "A search also finds aspects. Tick the box to see them without a search.", "Their tiles open the spirit with that aspect." } : null,
                new[] { "Typos", "Wrong letters, missing spaces and another word order are fine. (try: " + (deck ? "[splendr]" : powers ? "[razer sharp]" : spirits ? "[ligtning]" : "[dahanraid]") + ")" },
                new[] { "Conditions", "Choose them from the list that opens when you click the bar, or type them.",
                    deck ? "[element:fire]   [speed:fast]   [cost:<=3]   [range:sacredsite]   [target:dahan]" : powers ? "[element:fire]   [speed:fast]   [cost:3]   [cost:<=2]   [range:sacredsite]   [target:noinvaders]" : spirits ? "[complexity:low]   [type:aspect]   [expansion:natureincarnate]" : "[type:fear]   [type:event]   [expansion:jaggedearth]",
                    "They go together with words. (try: " + (powers ? "[element:fire dahan]" : spirits ? "[complexity:low defend]" : "[type:fear city]") + ")" },
                powers ? new[] { "Several", "[element:fire element:water]   cards with both", "[element:fire,water]   cards with fire or water", "[-element:fire]   cards without fire" }
                    : spirits ? new[] { "Several", "[complexity:low expansion:coregame]   both have to fit", "[complexity:low,moderate]   one of them has to fit", "[-expansion:coregame]   all but the core game" }
                    : new[] { "Several", "[type:fear expansion:jaggedearth]   both have to fit", "[type:fear,event]   one of them has to fit", "[-type:blight]   all but the blight cards" },
                new[] { "Tab key", "Puts in what is golden in the list." },
                deck ? new[] { "Number", "24/100 in the bar: 24 of the 100 cards in this window were found." } : null,
                powers && !deck ? new[] { "Small text", "Under a card you see where it was found.", "Unique cards and innate powers also show whose they are." } : new[] { "Small text", "Under a " + (spirits ? "tile" : "card") + " you see where it was found." },
                deck ? new[] { "Other piles", "A note tells you when a card with that title is in another deck or discard pile.", "Press the note to open that window." } : null,
                powers && !deck ? new[] { "Check boxes", "Tick them to list and search unique power cards and innate powers too." } : null,
                deck ? null : new[] { "Expansions", "The button at the top right chooses one, and only that one is searched." },
                new[] { "Esc key", "Leaves the search bar. Once more " + (deck ? "closes the window." : "leaves the card library.") }
            }.Where(p => p != null).ToArray();
        }
    }
}
