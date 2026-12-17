using System;
using System.Collections.Generic;
using SustainabilityGame.Rifiuti;
using SustainabilityGame.Verde;
using UnityEngine;

namespace SustainabilityGame.Punteggio
{
    /// <summary>
    /// The sustainability score (Figma board, "flow" section). It starts at 0 and moves between
    /// -<see cref="Massimo"/> and +<see cref="Massimo"/> (12 negative and 12 positive segments).
    /// Every valid interaction adds or removes points according to its rule:
    ///  - food bought: hot dog -1, vegetable empanada +1, bottled water -1 (every purchase);
    ///  - food bought and dropped on the ground before eating it (hot dog, empanada, water bottle) -1,
    ///    picked up again +1 (see <see cref="SustainabilityGame.Cibo.Cibo"/>);
    ///  - fountains: refill the reusable bottle, close the tap and leave the area +1;
    ///    leave a tap running -1 (see <see cref="SustainabilityGame.Acqua.Fontanella"/>);
    ///  - picnic areas: after eating, leave without litter +1, with litter -1 (<see cref="AreePicnic"/>);
    ///  - litter: every item thrown away is counted as sorted correctly (recycling bin of its category)
    ///    or wrongly (another recycling bin, or the unsorted-waste bin); every 5 correct +1, every
    ///    5 wrong -1. The dirty napkin and the empty bottle left after eating count like any litter;
    ///  - plants: every 5 different saplings watered +1.
    /// The bar is only a gamification indicator: it does not drive the park's transformations.
    /// Created by itself when the scene starts, together with the bar (<see cref="BarraPunteggio"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class GestorePunteggio : MonoBehaviour
    {
        public const int Massimo = 12;
        /// <summary>How many sorted items (or watered plants) make one point.</summary>
        public const int Blocco = 5;

        public struct Voce
        {
            public float tempo;
            public int delta;
            public int totale;
            public string motivo;
        }

        public static GestorePunteggio Istanza { get; private set; }
        public static int Punti { get; private set; }
        public static IReadOnlyList<Voce> Storico => storico;
        /// <summary>Raised at every change: points added (negative = removed) and why.</summary>
        public static event Action<int, string> PuntiCambiati;
        /// <summary>Raised at every purchase at the kiosk or the market, with Cibo.tipo
        /// ("hotdog", "empanada", "acqua"): e.g. the plastic bottles of <see cref="BottiglieAcquisto"/>.</summary>
        public static event Action<string> Acquistato;

        public static int RifiutiCorretti { get; private set; }
        public static int RifiutiSbagliati { get; private set; }
        public static int PianteAnnaffiate { get; private set; }

        static readonly List<Voce> storico = new List<Voce>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Azzera()
        {
            Punti = 0; RifiutiCorretti = 0; RifiutiSbagliati = 0; PianteAnnaffiate = 0;
            storico.Clear(); PuntiCambiati = null; Acquistato = null; Istanza = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Crea()
        {
            if (FindAnyObjectByType<GestorePunteggio>() != null) return;
            var go = new GameObject("_Punteggio");
            go.AddComponent<GestorePunteggio>();
            go.AddComponent<AreePicnic>();
            go.AddComponent<BarraPunteggio>();
        }

        void Awake() { Istanza = this; }
        void OnDestroy() { if (Istanza == this) Istanza = null; }

        void OnEnable()
        {
            RegistroRifiuti.RifiutoGettato += SuRifiuto;
            Alberello.AlberoCresciuto += SuAlbero;
        }

        void OnDisable()
        {
            RegistroRifiuti.RifiutoGettato -= SuRifiuto;
            Alberello.AlberoCresciuto -= SuAlbero;
        }

        /// <summary>Adds (or removes) points; the total stays within the bar.</summary>
        public static void Aggiungi(int delta, string motivo)
        {
            if (delta == 0) return;
            Punti = Mathf.Clamp(Punti + delta, -Massimo, Massimo);
            storico.Add(new Voce { tempo = Time.time, delta = delta, totale = Punti, motivo = motivo });
            Debug.Log($"[Punteggio] {(delta > 0 ? "+" : "")}{delta} {motivo} -> {Punti}");
            PuntiCambiati?.Invoke(delta, motivo);
        }

        // ---- rules -------------------------------------------------------------------------

        /// <summary>Something bought at the kiosk or at the market (Cibo.tipo).</summary>
        public static void Acquisto(string tipo)
        {
            switch (tipo)
            {
                case "hotdog": Aggiungi(-1, "Hot dog"); break;
                case "empanada": Aggiungi(+1, "Vegetable empanada"); break;
                case "acqua": Aggiungi(-1, "Bottled water"); break;
            }
            Acquistato?.Invoke(tipo);
        }

        static void SuRifiuto(RegistroRifiuti.Evento e)
        {
            // every item counts, the napkin / empty bottle left after eating included
            // (those are also judged by the picnic area when the player leaves it);
            // single items give no points: every 5 of a kind do
            if (!InIndifferenziata(e) && e.categoriaContenitore == e.categoriaRifiuto)
            {
                RifiutiCorretti++;
                Debug.Log($"[Punteggio] rifiuto corretto ({RifiutiCorretti % Blocco}/{Blocco})");
                if (RifiutiCorretti % Blocco == 0) Aggiungi(+1, $"{Blocco} items sorted correctly");
            }
            else
            {
                RifiutiSbagliati++;
                Debug.Log($"[Punteggio] rifiuto sbagliato ({RifiutiSbagliati % Blocco}/{Blocco})");
                if (RifiutiSbagliati % Blocco == 0) Aggiungi(-1, $"{Blocco} items sorted wrongly");
            }
        }

        /// <summary>Food bought (not yet eaten) has come to rest on the ground.</summary>
        public static void CiboATerra(string nome) => Aggiungi(-1, $"Dropped {nome} on the ground");

        /// <summary>That food has been picked up again.</summary>
        public static void CiboRaccolto(string nome) => Aggiungi(+1, $"Picked up {nome}");

        /// <summary>Thrown into an unsorted-waste bin (an ordinary bin or the INDIFFERENZIATO one):
        /// always counted as sorted wrongly, whatever the item.</summary>
        public static bool InIndifferenziata(RegistroRifiuti.Evento e) =>
            e.categoriaContenitore == CategoriaRifiuto.Generico || e.categoriaContenitore == CategoriaRifiuto.Indifferenziato;

        static void SuAlbero(Alberello a, GameObject albero)
        {
            // a sapling grows only once, so every event is a different plant
            PianteAnnaffiate++;
            if (PianteAnnaffiate % Blocco == 0) Aggiungi(+1, $"{Blocco} plants watered");
        }
    }
}
