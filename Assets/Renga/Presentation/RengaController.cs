using Renga.Core;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Renga.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class RengaController : MonoBehaviour
    {
        private GameSession session;
        private VisualElement screen;
        private BoardView board;
        private FontAsset font;

        public GameSnapshot Snapshot => session.Snapshot;

        private void OnEnable()
        {
            screen = GetComponent<UIDocument>().rootVisualElement.Q("screen");
            // Advanced text can overestimate glyph advances with the dynamic Hiragino font.
            screen.style.unityTextGenerator = TextGeneratorType.Standard;
            if (!font)
            {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                font = FontAsset.CreateFontAsset("Yu Gothic", "Medium", 64);
#else
                font = FontAsset.CreateFontAsset("Hiragino Sans", "W5", 64);
#endif
            }
            if (font)
                screen.style.unityFontDefinition = FontDefinition.FromSDFFont(font);

            board = new BoardView(screen.Q("board"));
            session ??= new GameSession(new FoodRandom());
            Render();
        }

        private void Render()
        {
            var state = Snapshot;
            board.Render(state);
            screen.Q<Label>("score").text = state.Score.ToString();
            screen.Q<Label>("rows").text = state.ClearedRowCount.ToString();
            screen.Q<Label>("turns").text = state.TurnCount.ToString();
            screen.Q<Label>("length").text = state.Snake.Count.ToString();
            screen.Q<Label>("available").text = (state.Snake.Count - 3).ToString();
            screen.Q<Label>("status").text = "入力待ち";
        }

        private void OnDestroy()
        {
            if (font)
                Destroy(font);
        }
    }
}
