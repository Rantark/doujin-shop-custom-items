using System;
using Hshop;
using Hshop.Game;
using Hshop.Game.Gacha;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Acrylic stands: a standee cut from the picture's alpha with the game's own cutout mesh (the one capsule
    /// acrylic stands are made with), on the game's stand base, sold as a goods product on the shelf.
    internal static class Stand
    {
        public const string Id = "acrylic_stand";
        private const float Height = .10f;      // the plate, in metres: the game's capsule stands are 100 mm
        private const float BaseLift = .004f;   // the plate starts above the foot, as in the game's capsule stands

        public static void Make(ProductData data, CatalogueItem line, Texture2D pic, GameConfig cfg)
        {
            GachaConfig g = GachaConfig.Load() ?? throw new Exception("this version of the game has no capsule toys to take the stand from");
            if (g.acrylic == null || g.print == null) throw new Exception("the game's capsule toys have no acrylic materials");
            (Mesh plate, Mesh print, CutoutMesh.Shape shape) = GachaToys.Cut("custom-stand/" + line.id + "#" + pic.GetInstanceID(), pic, Height, .0015f, .003f, printInside: true);
            if (plate == null) throw new Exception("the stand could not be cut from the picture");

            var root = new GameObject("custom_" + line.id);
            root.transform.SetParent(Models.Shelf, false);
            Transform body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            Part(body, "Acrylic", plate, g.acrylic, g.acrylic, g.acrylic).transform.localPosition = new Vector3(0f, BaseLift, 0f);

            Texture2D art = Art.Finish(pic, line.id + "_stand");
            GameObject printed = null;
            if (print != null)
            {
                Material mat = new Material(g.print) { name = "PROD_Cover_custom_" + line.id, hideFlags = HideFlags.DontSave };
                mat.SetTexture("_BaseMap", art);
                printed = Part(body, "Print", print, mat);
                printed.transform.localPosition = new Vector3(0f, BaseLift, 0f);
            }
            if (g.standBase != null)
            {
                GameObject b = Object.Instantiate(g.standBase, body);
                b.name = g.standBase.name;
                b.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * g.standBase.transform.localRotation;
                b.transform.localPosition = Vector3.zero;
                foreach (Collider c in b.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            }

            // The whole thing centred on the prefab's origin, like the game's own goods prefabs.
            Bounds bounds = GachaToys.RendererBounds(root);
            body.position -= bounds.center - root.transform.position;

            Product product = root.AddComponent<Product>();
            product.format = ProductFormat.Goods;
            if (printed != null)
            {
                product.coverRenderer = printed.GetComponent<Renderer>();
                product.coverSlot = 0;
                product.coverBase = product.coverRenderer.sharedMaterials[0];
            }
            Bounds box = GachaToys.RendererBounds(root);
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = root.transform.InverseTransformPoint(box.center);
            collider.size = box.size;

            data.prefab = root;
            data.packaging = GoodsPack.OppStand;
            // The product's picture goes onto the print mesh as it is (its UVs run 0..1 over the picture).
            data.skin = art;
            data.cover = art;
            Plugin.Log.LogInfo($"{line.id}: acrylic stand {shape.w * 1000:F0} x {shape.h * 1000:F0} mm, {print?.vertexCount ?? 0} print vertices"
                + (shape.outline.Count == 0 ? ". No outline in the picture: a plain plate" : ""));
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }
    }
}
