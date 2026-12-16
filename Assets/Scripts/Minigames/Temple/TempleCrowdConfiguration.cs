using UnityEngine;

namespace CrossTheLine.Minigames.Temple
{
    public sealed class TempleCrowdConfiguration : MonoBehaviour
    {
        [Tooltip("웨이브별 등장 순서, 무리 크기, 등장 간격과 제한 시간")]
        public TempleWaveConfiguration[] wavePrefabs;
        [HideInInspector] public TempleClearingGame.Wave[] waves;

        [Tooltip("배열 순서: 소, 양, 비둘기, 소 상인, 환전상, 서기관, 바리새인, 대제사장, 양 상인, 비둘기 상인")]
        public TempleClearingGame.Appearance[] appearances;
    }
}
