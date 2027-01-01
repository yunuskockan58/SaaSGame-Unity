using System.Collections.Generic;
using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>How the office walls are shown: near walls lowered, all standing, or all lowered.</summary>
    public enum WallMode { Cutaway, Up, Down }

    /// <summary>
    /// Wall sizes, and the cutaway view: a wall that stands between the camera and a room is drawn as a low curb,
    /// the walls behind the room stay at full height.
    /// </summary>
    public sealed class WallView
    {
        public const float Height = 2.40f;
        public const float DoorHeight = 1.74f;
        public const float LeafHeight = 1.71f;
        public const float WindowBottom = 0.80f;
        public const float WindowTop = 1.80f;
        public const float LowHeight = 0.16f;
        /// <summary>Lower edge of a wall AC, above the door line.</summary>
        public const float AcY = 1.92f;
        public const float LampY = 1.56f;
        /// <summary>Lower edge of a painting: above a sofa or a desk.</summary>
        public const float PaintingY = 1.10f;
        /// <summary>Windows side by side become one large window, lower and taller than a single one.</summary>
        public const float WideWindowBottom = 0.42f;
        public const float WideWindowTop = 2.08f;

        private const float FacingMin = 0.15f;

        public static WallMode Mode = WallMode.Cutaway;

        public sealed class Piece
        {
            public GameObject Tall;
            public GameObject Low;
            public bool AlongX;
            public bool RoomNegative;
            public bool RoomPositive;
            public bool Lowered;
        }

        private readonly List<Piece> _pieces = new List<Piece>();
        public IReadOnlyList<Piece> Pieces => _pieces;
        private readonly List<(GameObject tall, GameObject low, List<Piece> walls)> _posts = new List<(GameObject, GameObject, List<Piece>)>();
        private bool _pov;
        private Vector3 _toCamera = new Vector3(0.7f, 0f, 0.7f);

        /// <summary>Direction on the floor from the point the camera looks at to the camera.</summary>
        public static Vector3 ToCamera(Vector3 camera, Vector3 focus)
        {
            var h = new Vector3(camera.x - focus.x, 0f, camera.z - focus.z);
            return h.sqrMagnitude < 0.0001f ? new Vector3(0.7071f, 0f, 0.7071f) : h.normalized;
        }

        /// <summary>True when a wall hides a room from the camera. Negative and positive are its sides along z (wall along x) or x.</summary>
        public static bool Lowers(bool pov, Vector3 toCamera, bool alongX, bool roomNegative, bool roomPositive)
        {
            if (pov || Mode == WallMode.Up) return false;
            if (Mode == WallMode.Down) return true;
            var facing = alongX ? toCamera.z : toCamera.x;
            return (facing > FacingMin && roomNegative) || (facing < -FacingMin && roomPositive);
        }

        public void Clear()
        {
            _pieces.Clear();
            _posts.Clear();
        }

        public Piece Add(GameObject tall, GameObject low, bool alongX, bool roomNegative, bool roomPositive)
        {
            var piece = new Piece { Tall = tall, Low = low, AlongX = alongX, RoomNegative = roomNegative, RoomPositive = roomPositive };
            _pieces.Add(piece);
            return piece;
        }

        /// <summary>A corner post stands as long as one of its walls does.</summary>
        public void AddPost(GameObject tall, GameObject low, List<Piece> walls) => _posts.Add((tall, low, walls));

        public void Look(bool pov, Vector3 toCamera)
        {
            _pov = pov;
            _toCamera = toCamera;
            Apply();
        }

        public void Apply()
        {
            foreach (var p in _pieces)
            {
                p.Lowered = Lowers(_pov, _toCamera, p.AlongX, p.RoomNegative, p.RoomPositive);
                Show(p.Tall, !p.Lowered);
                Show(p.Low, p.Lowered);
            }
            foreach (var (tall, low, walls) in _posts)
            {
                var standing = walls.Count == 0 && !_pov && Mode != WallMode.Down;
                foreach (var w in walls) standing |= !w.Lowered;
                Show(tall, standing);
                Show(low, !standing);
            }
        }

        private static void Show(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
