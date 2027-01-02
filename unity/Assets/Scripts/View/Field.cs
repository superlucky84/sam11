using Sam11.Core;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>헥스 좌표와 Unity 공간을 잇는다. 1단위는 1미터이고 북쪽이 +z다 (DC-34).</summary>
    public static class Field
    {
        public const float HexSize = (float)FieldMaker.CellSize;
        public const float HexWidth = 15.588457f;

        public static Vector3 Center(HexCoord c)
        {
            (double x, double y) = Hex.ToPlane(c, HexSize);
            return new Vector3((float)x, 0, -(float)y);
        }

        public static HexCoord At(float x, float z) => Hex.FromPlane(x, -z, HexSize);

        /// <summary>Hex.Directions의 방향을 y축 회전(라디안)으로 바꾼다. 모델은 +z를 본다.</summary>
        public static float Yaw(int direction)
        {
            Vector3 d = Center(Hex.Directions[direction]);
            return Mathf.Atan2(d.x, d.z);
        }

        public static Color Parse(string html) => ColorUtility.TryParseHtmlString(html, out Color c) ? c : Color.magenta;
    }
}
