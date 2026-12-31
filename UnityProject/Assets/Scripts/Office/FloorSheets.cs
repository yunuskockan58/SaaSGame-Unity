using System;
using System.Collections.Generic;
using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>
    /// Floor patterns drawn over 4x4 grid cells (2.4 m), so boards and tiles run on across cell borders
    /// instead of restarting in every cell.
    /// </summary>
    public static class FloorSheets
    {
        private const int Cells = 4;
        private const int Size = 512;

        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Mesh[] Tiles = new Mesh[Cells * Cells];

        /// <summary>Unit box top (with thin sides left out) whose texture continues from the neighbouring cell.</summary>
        public static Mesh TileMesh(int x, int y)
        {
            var mx = ((x % Cells) + Cells) % Cells;
            var my = ((y % Cells) + Cells) % Cells;
            var i = my * Cells + mx;
            if (Tiles[i] != null) return Tiles[i];
            const float k = 1f / Cells;
            var mesh = new Mesh
            {
                name = $"FloorCell_{mx}_{my}",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[]
                {
                    new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
                    new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, -0.5f),
                },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[]
                {
                    new Vector2(mx * k, my * k), new Vector2(mx * k, (my + 1) * k),
                    new Vector2((mx + 1) * k, (my + 1) * k), new Vector2((mx + 1) * k, my * k),
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            Tiles[i] = mesh;
            return mesh;
        }

        public static Texture2D Texture(string id)
        {
            if (Textures.TryGetValue(id, out var cached) && cached != null) return cached;
            var rng = new System.Random(4107);
            Func<int, int, float> pattern;
            switch (id)
            {
                case "wood": pattern = Boards(rng); break;
                case "tech_tile":
                case "concrete": pattern = Slabs(rng, 128, 0.90f, 0.015f); break;
                case "stone_path":
                case "stone": pattern = Slabs(rng, 128, 0.84f, 0.05f); break;
                case "marble": pattern = Slabs(rng, 256, 0.88f, 0.012f); break;
                case "acoustic_carpet":
                case "carpet": pattern = (x, y) => 0.95f + ((x ^ y) & 1) * 0.02f + ((float)rng.NextDouble() - 0.5f) * 0.08f; break;
                default: pattern = (x, y) => 1f; break;
            }

            var px = new Color32[Size * Size];
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var v = (byte)Mathf.RoundToInt(Mathf.Clamp01(pattern(x, y)) * 255f);
                    px[y * Size + x] = new Color32(v, v, v, 255);
                }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = $"FloorSheet_{id}",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            Textures[id] = tex;
            return tex;
        }

        private static Func<int, int, float> Boards(System.Random rng)
        {
            const int width = 32; // 15 cm boards
            const int rows = Size / width;
            var joints = new int[rows, 2];
            var tone = new float[rows, 2];
            var streak = new float[Size];
            for (var r = 0; r < rows; r++)
            {
                joints[r, 0] = rng.Next(0, Size);
                joints[r, 1] = (joints[r, 0] + rng.Next(190, 322)) % Size;
                tone[r, 0] = 0.90f + 0.10f * (float)rng.NextDouble();
                tone[r, 1] = 0.90f + 0.10f * (float)rng.NextDouble();
            }
            for (var i = 0; i < Size; i++) streak[i] = ((float)rng.NextDouble() - 0.5f) * 0.035f;
            return (x, y) =>
            {
                var r = y / width;
                var fromFirst = (x - joints[r, 0] + Size) % Size;
                var span = (joints[r, 1] - joints[r, 0] + Size) % Size;
                var second = fromFirst >= span;
                if (y % width == 0 || fromFirst == 0 || fromFirst == span) return 0.70f;
                var grain = 0.012f * Mathf.Sin(x * 2f * Mathf.PI * 3f / Size + y * 1.7f);
                return tone[r, second ? 1 : 0] + streak[y] + grain;
            };
        }

        private static Func<int, int, float> Slabs(System.Random rng, int size, float seam, float spread)
        {
            var n = Size / size;
            var tone = new float[n, n];
            for (var i = 0; i < n; i++)
                for (var j = 0; j < n; j++) tone[i, j] = 1f - spread * (float)rng.NextDouble();
            return (x, y) => x % size == 0 || y % size == 0 ? seam : tone[x / size, y / size] - 0.012f * (float)rng.NextDouble();
        }
    }
}
