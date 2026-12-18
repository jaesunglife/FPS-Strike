using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 씬에 아무것도 없어도 플레이를 누르면 게임 전체(맵, 카메라, 소리, 입력)가 코드로 만들어집니다.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindFirstObjectByType<Game>() != null) return;
            new GameObject("FPS Strike").AddComponent<Game>();
        }
    }
}
