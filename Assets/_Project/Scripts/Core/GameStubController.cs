using UnityEngine;

namespace AlDana
{
    /// <summary>M0 stand-in for the Game scene: lets QA reach GameOver and Victory through SceneFlow. Replaced in M1.</summary>
    public class GameStubController : MonoBehaviour
    {
        void Awake() => GameHooks.ForceEnd = End;
        void OnDestroy() { if (GameHooks.ForceEnd == End) GameHooks.ForceEnd = null; }

        void End(bool won)
        {
            SceneFlow.LastResult = new RunResult { won = won, bestScore = SaveService.BestScore };
            SceneFlow.Instance.Load(won ? SceneId.Victory : SceneId.GameOver);
        }
    }
}
