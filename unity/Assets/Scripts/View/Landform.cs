using Unity.Mathematics;

namespace Sam11.View
{
    /// <summary>전장과 대륙의 땅 모양을 만드는 계산. Burst에서도 쓰므로 값만 주고받는다.</summary>
    internal static class Landform
    {
        /// <summary>부드러운 굴곡. 대략 −1~1</summary>
        public static float Fbm(float2 p, int octaves)
        {
            float sum = 0, size = 1, total = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += size * noise.cnoise(p + i * new float2(17.3f, -9.1f));
                total += size;
                size *= .5f;
                p *= 2.03f;
            }
            return sum / total;
        }

        /// <summary>날이 선 산등성이. 0~1</summary>
        public static float Ridge(float2 p, int octaves)
        {
            float sum = 0, size = 1, total = 0, weight = 1;
            for (int i = 0; i < octaves; i++)
            {
                float n = math.saturate(1 - math.abs(noise.cnoise(p + i * new float2(13.7f, 5.9f)) * 1.25f));
                n *= n;
                sum += size * n * weight;
                weight = math.saturate(n * 1.6f);
                total += size;
                size *= .5f;
                p *= 2.07f;
            }
            return sum / total;
        }

        public static float Smooth(float a, float b, float x)
        {
            float t = math.saturate((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }
    }
}
