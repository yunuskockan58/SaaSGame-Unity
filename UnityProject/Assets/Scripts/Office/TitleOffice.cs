using SaaSGame.Adapters;
using SaaSGame.UI;
using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>Furniture of the small office behind the title screen.</summary>
    public static class TitleOffice
    {
        public static GameObject Build(Transform parent)
        {
            var root = NodeHelpers.CreateNode3D("TitleOffice", parent);
            Put("desk_1", -1.55f, -1.20f, 0.76f, 180f, 0f);
            Put("pc_1", -1.55f, -1.20f, 0.45f, 180f, 0.76f);
            Put("plant", -2.95f, -2.45f, 0.95f);
            Put("floor_lamp", -2.95f, -1.30f, 1.55f);
            Put("project_board", 0.15f, -2.60f, 1.68f, 180f);
            Put("snack", 1.60f, -2.55f, 1.40f, 180f);
            Put("sofa", 1.90f, 0.10f, 0.80f, 90f);
            Put("plant", 2.75f, -2.45f, 0.80f, 90f);
            return root;

            void Put(string id, float x, float z, float height, float degrees = 0f, float y = 0f)
                => Main.PlaceAsset(id, new Vector3(x, y, z), height, degrees * Mathf.Deg2Rad, root.transform);
        }
    }
}
