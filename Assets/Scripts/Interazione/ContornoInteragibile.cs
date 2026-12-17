using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SustainabilityGame.Interazione
{
    /// <summary>
    /// Outline (shader SustainabilityGame/Contorno, material Resources/Contorno_Selezione, drawn around the
    /// stencil mask of Resources/Contorno_Maschera, so open meshes are outlined whole) around what can be
    /// used, the only hint the game gives:
    ///   - grabbable objects, the market stalls, the pages of the open kiosk menu: while a hand points at
    ///     them or reaches them (and nobody holds them); the kiosk itself is not outlined, its closed menu
    ///     on the counter is instead, while the kiosk is pointed at (MenuChiosco);
    ///   - things that are used without pointing at them (<see cref="Forzato"/>): the bin a held piece of
    ///     litter would be thrown into, the basket a held object would go into, the drinking fountain
    ///     close enough to open its tap.
    /// Added automatically to every grabbable object and dispenser when it registers with the interaction
    /// manager, so food, tissues and bottles created during the game get it too; bins and fountains add it
    /// themselves. The outline renderers are shown and hidden with forceRenderingOff.
    /// </summary>
    [DisallowMultipleComponent]
    public class ContornoInteragibile : MonoBehaviour
    {
        static Material materiale;
        XRBaseInteractable interattivo;
        readonly List<Renderer> contorni = new List<Renderer>();
        bool visibile;

        /// <summary>True while the outline is drawn.</summary>
        public bool Visibile => visibile;
        /// <summary>Draw the outline even without hover (e.g. the basket targeted by a held object).</summary>
        public bool Forzato { get; set; }
        /// <summary>Outline only this object's own mesh, not its children (e.g. the fountain, whose
        /// water jet is a child). Set it right after adding the component.</summary>
        public bool soloQuestoOggetto;

        // ---- automatic setup ---------------------------------------------------------------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Avvia()
        {
            foreach (var g in FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Aggiungi(g);
            foreach (var m in FindObjectsByType<XRInteractionManager>(FindObjectsSortMode.None))
                m.interactableRegistered += e => Aggiungi(e.interactableObject as XRBaseInteractable);
        }

        /// <summary>Grabbable objects, dispensers (kiosk, market) and menu pages; not other
        /// interactables (teleport areas, UI).</summary>
        static void Aggiungi(XRBaseInteractable g)
        {
            if (g == null || g.GetComponent<ContornoInteragibile>() != null) return;
            // the kiosk is not outlined: its menu on the counter is (MenuChiosco)
            if (g is SustainabilityGame.Cibo.Distributore d && d.menu != null) return;
            if (g is XRGrabInteractable || g is SustainabilityGame.Cibo.Distributore || g is SustainabilityGame.Cibo.ArticoloMenu)
                g.gameObject.AddComponent<ContornoInteragibile>();
        }

        /// <summary>The object's outline, added if missing.</summary>
        public static ContornoInteragibile Di(GameObject go, bool soloQuesto = false)
        {
            var c = go.GetComponent<ContornoInteragibile>();
            if (c == null) { c = go.AddComponent<ContornoInteragibile>(); c.soloQuestoOggetto = soloQuesto; }
            return c;
        }

        // ---- outline ------------------------------------------------------------------------
        void Start()
        {
            interattivo = GetComponent<XRBaseInteractable>();
            if (materiale == null) materiale = Resources.Load<Material>("Contorno_Selezione");
            if (maschera == null) maschera = Resources.Load<Material>("Contorno_Maschera");
            if (materiale == null) { enabled = false; return; }
            var renderers = soloQuestoOggetto ? GetComponents<Renderer>() : GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r.gameObject.name.StartsWith("_")) continue;            // other effects (glow, outlines)
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                Mesh mesh = null;
                if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh; }
                if (mesh == null) continue;
                // the mask marks the object's pixels, the outline is drawn only around them
                // two lines: along the normals (closed and concave shapes) and away from the centre (sheets)
                if (maschera != null) contorni.Add(Crea("_Contorno_Maschera", r, mesh, maschera, 0f));
                contorni.Add(Crea("_Contorno", r, mesh, materiale, 1f));
                if (maschera != null) contorni.Add(Crea("_Contorno_Radiale", r, mesh, materiale, 0f));
            }
        }

        static Material maschera;
        static readonly int CentroOS = Shader.PropertyToID("_CentroOS");

        static readonly int Modo = Shader.PropertyToID("_Modo");

        static Renderer Crea(string nome, Renderer r, Mesh mesh, Material mat, float modo)
        {
            var go = new GameObject(nome);
            go.layer = r.gameObject.layer;
            go.transform.SetParent(r.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var c = go.AddComponent<MeshRenderer>();
            var mats = new Material[mesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            c.sharedMaterials = mats;
            c.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.receiveShadows = false;
            c.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            c.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            c.forceRenderingOff = true;
            // the outline is pushed away from the middle of the mesh where its normals face the eye
            var blocco = new MaterialPropertyBlock();
            blocco.SetVector(CentroOS, mesh.bounds.center);
            blocco.SetFloat(Modo, modo);
            c.SetPropertyBlock(blocco);
            return c;
        }

        void LateUpdate()
        {
            bool on = interattivo != null
                ? interattivo.enabled && !interattivo.isSelected && (interattivo.isHovered || Forzato)
                : Forzato;
            if (on == visibile) return;
            visibile = on;
            foreach (var c in contorni) if (c != null) c.forceRenderingOff = !on;
        }

        void OnDisable()
        {
            visibile = false;
            foreach (var c in contorni) if (c != null) c.forceRenderingOff = true;
        }
    }
}
