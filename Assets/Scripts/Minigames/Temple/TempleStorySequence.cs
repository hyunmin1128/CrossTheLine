using System.Collections;
using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleStorySequence : MonoBehaviour
    {
        [SerializeField] HomeDialogueUI dialogue;
        [SerializeField] GameObject openingActors, endingActors;
        [SerializeField] Transform playerStart;
        [SerializeField] HomeDialogueLine[] opening, ending;
        [SerializeField] string nextScene = "MainScene4";
        [SerializeField, Min(.01f)] float fadeSeconds = .45f;
        TempleClearingGame game;
        TempleEndingView results;
        bool continuing;
        int resultsFrame;

        public Vector3 StartPosition => playerStart.position;

        public void PlayOpening(TempleClearingGame owner)
        {
            game = owner;
            game.player.position = StartPosition;
            game.playerArt.enabled = false;
            game.SetGameplayVisible(false);
            openingActors.SetActive(true);
            endingActors.SetActive(false);
            StartCoroutine(OpeningAfterFade());
        }

        IEnumerator OpeningAfterFade()
        {
            while (SceneFadeTransition.IsTransitioning) yield return null;
            if (game.State == TempleClearingGame.Phase.Introduction)
                dialogue.Begin(opening, game.Begin);
        }

        public void HideTableau()
        {
            if (dialogue.IsOpen) dialogue.Close();
            openingActors.SetActive(false);
            endingActors.SetActive(false);
            game.playerArt.enabled = true;
        }

        public void ResultsReady(TempleEndingView view)
        {
            results = view;
            continuing = false;
            resultsFrame = Time.frameCount;
        }

        public void Advance()
        {
            if (dialogue.IsOpen)
                dialogue.Advance();
            else if (game.State == TempleClearingGame.Phase.Complete)
                ContinueAfterResults();
        }

        public void ContinueAfterResults()
        {
            if (continuing || Time.frameCount <= resultsFrame || (results && !results.Ready)) return;
            continuing = true;
            StartCoroutine(PlayEnding());
        }

        IEnumerator PlayEnding()
        {
            SceneFadeTransition.FadeToView(() =>
            {
                if (results) results.gameObject.SetActive(false);
                game.playerArt.enabled = false;
                endingActors.SetActive(true);
            }, fadeSeconds);
            while (SceneFadeTransition.IsTransitioning) yield return null;
            dialogue.Begin(ending, () => SceneFadeTransition.Load(nextScene, fadeSeconds));
        }
    }
}
