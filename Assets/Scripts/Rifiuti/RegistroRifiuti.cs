using System;
using System.Collections.Generic;
using UnityEngine;

namespace SustainabilityGame.Rifiuti
{
    /// <summary>Records every item thrown away. Nothing judges it yet:
    /// the data will drive scoring and feedback later.</summary>
    public static class RegistroRifiuti
    {
        [Serializable]
        public struct Evento
        {
            public float tempo;
            public string rifiuto;
            public string tipo;
            public CategoriaRifiuto categoriaRifiuto;
            public string contenitore;
            public CategoriaRifiuto categoriaContenitore;
            /// <summary>True when a recycling bin matches the item's category.</summary>
            public bool categoriaCorretta;
            /// <summary>True when the item went into a recycling bin of any kind.</summary>
            public bool inDifferenziata;
            /// <summary>The napkin or empty bottle left after eating (scored by the picnic area,
            /// not by the sorting counters).</summary>
            public bool avanzoCibo;
        }

        static readonly List<Evento> eventi = new List<Evento>();
        public static IReadOnlyList<Evento> Eventi => eventi;
        public static event Action<Evento> RifiutoGettato;

        public static Evento Registra(Rifiuto r, Contenitore c)
        {
            var e = new Evento
            {
                tempo = Time.time,
                rifiuto = r.name,
                tipo = r.tipo,
                categoriaRifiuto = r.categoria,
                contenitore = c.name,
                categoriaContenitore = c.categoria,
                categoriaCorretta = c.Differenziata && c.categoria == r.categoria,
                inDifferenziata = c.Differenziata,
                avanzoCibo = r.avanzoCibo
            };
            eventi.Add(e);
            RifiutoGettato?.Invoke(e);
            Debug.Log($"[Rifiuti] {e.tipo} ({e.categoriaRifiuto}) -> {e.contenitore} ({e.categoriaContenitore})" +
                      (e.inDifferenziata ? (e.categoriaCorretta ? " corretto" : " categoria diversa") : " cestino generico"));
            return e;
        }

        public static void Azzera() => eventi.Clear();

        // reset between Play sessions when domain reload is disabled
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void AzzeraAllAvvio() { eventi.Clear(); RifiutoGettato = null; }
    }
}
