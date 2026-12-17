using UnityEngine;

namespace SustainabilityGame.Rifiuti
{
    /// <summary>Trigger over a bin: litter that enters it (or is released inside it) is thrown away.</summary>
    public class ZonaRaccolta : MonoBehaviour
    {
        public Contenitore contenitore;

        void OnTriggerEnter(Collider altro) => Prova(altro);
        void OnTriggerStay(Collider altro) => Prova(altro);

        void Prova(Collider altro)
        {
            var r = altro.attachedRigidbody != null ? altro.attachedRigidbody.GetComponent<Rifiuto>() : altro.GetComponentInParent<Rifiuto>();
            if (r == null || r.Smaltito || r.InMano || contenitore == null) return;
            // bins standing side by side have overlapping zones: the item goes into the closest one
            Contenitore migliore = contenitore;
            Vector3 p = r.Centro;
            float md = Orizzontale(contenitore.Centro, p);
            foreach (var c in Contenitore.Tutti)
            {
                if (c == null || c == contenitore) continue;
                float d = Orizzontale(c.Centro, p);
                if (d < md) { md = d; migliore = c; }
            }
            RegistroRifiuti.Registra(r, migliore);
            r.Getta(migliore);   // flies into the mouth of the bin, then disappears inside
        }

        static float Orizzontale(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
