using UnityEngine;

namespace Oyun
{
    /// <summary>
    /// Oyunu başlatır. Sahnede MatchManager yoksa otomatik oluşturur:
    /// yani boş bir sahnede bile Play'e basınca arena, karakterler ve arayüz kurulur.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<MatchManager>() != null) return;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            new GameObject("MatchManager").AddComponent<MatchManager>();
        }
    }
}
