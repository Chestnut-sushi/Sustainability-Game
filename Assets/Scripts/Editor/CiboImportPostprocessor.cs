using UnityEditor;
using UnityEngine;

namespace SustainabilityGame.EditorTools
{
    /// <summary>Food, tissue and bottle models (Assets/Models/Cibo) and picnic props (Assets/Models/Picnic):
    /// smoothed normals in UV3 for the selection outline (ContornoInteragibile), baked at every import.</summary>
    public class CiboImportPostprocessor : AssetPostprocessor
    {
        static readonly string[] Cartelle = { "Assets/Models/Cibo/", "Assets/Models/Picnic/" };
        public override uint GetVersion() => 2;

        void OnPostprocessModel(GameObject radice)
        {
            string p = assetPath.Replace('\\', '/');
            if (!System.Array.Exists(Cartelle, c => p.StartsWith(c))) return;
            foreach (var mf in radice.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) ParcoImportPostprocessor.CuociNormaliLisce(mf.sharedMesh);
        }
    }
}
