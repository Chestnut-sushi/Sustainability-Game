using UnityEngine;

namespace SustainabilityGame.Verde
{
    /// <summary>Particle effects built in code: the water jet of the watering can and the burst
    /// of leaves when a sapling becomes a tree. Both use one soft-dot particle material.</summary>
    public static class EffettiVerde
    {
        /// <summary>Water jet emitting along the +Z of <paramref name="punto"/>. Starts stopped.</summary>
        public static ParticleSystem Acqua(Transform punto, Material materiale)
        {
            var go = new GameObject("Getto_Acqua");
            go.transform.SetParent(punto, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 2.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 1f, 0.85f), new Color(0.8f, 0.93f, 1f, 0.7f));
            main.gravityModifier = 1f;
            main.maxParticles = 500;

            var emission = ps.emission;
            emission.rateOverTime = 160f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.015f;

            var colore = ps.colorOverLifetime;
            colore.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colore.color = g;

            // drops vanish when they hit the ground or the sapling
            var urti = ps.collision;
            urti.enabled = true;
            urti.type = ParticleSystemCollisionType.World;
            urti.mode = ParticleSystemCollisionMode.Collision3D;
            urti.quality = ParticleSystemCollisionQuality.Low;
            urti.lifetimeLoss = 1f;
            urti.bounce = 0f;

            Renderer(ps, materiale);
            return ps;
        }

        /// <summary>One-shot burst of green leaves, destroyed when done.</summary>
        public static void Foglie(Vector3 posizione, Material materiale)
        {
            var go = new GameObject("Foglie_Crescita");
            go.transform.position = posizione;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.7f, 0.25f), new Color(0.75f, 0.95f, 0.4f));
            main.gravityModifier = 0.35f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);   // dome pointing up

            var colore = ps.colorOverLifetime;
            colore.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colore.color = g;

            Renderer(ps, materiale);
            ps.Play();
        }

        static void Renderer(ParticleSystem ps, Material materiale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (materiale != null) r.sharedMaterial = materiale;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
