using UnityEngine;

/// <summary>
/// Small one-shot particle effects used all over the game, built in code (no prefabs to set up).
/// Each call spawns a burst that cleans itself up.
///
///   Fx.Sparkle(pos, color)  twinkles: pickups, switches, star fragments
///   Fx.Confetti(pos)        party colours: deliveries, the party popper
///   Fx.Dust(pos)            soft puffs: landings, springs, enemies appearing
///   Fx.HitSpark(pos)        a quick white flash + sparks: mallet/coin hits on enemies
///   Fx.Stars(pos)           little gold stars flying out: Pip losing a Smile Star
///   Fx.Splat(pos, normal)   cream blobs: a pie landing
///   Fx.Glass(pos)           glass shards: a cracked mirror
///   Fx.Shimmer(pos)         a rising mirror shimmer: going through a mirror
///   Fx.Tears(parent, pos)   a LOOPING drip of tear drops (Chortle crying); stays until destroyed
///   Fx.Motes(parent, color) LOOPING sparkles drifting up around something (Blue Sight); Play/Stop it
///
/// Particles use the soft dot and sparkle pictures in Resources/FX.
/// </summary>
public static class Fx
{
    public static readonly Color[] PartyColors =
    {
        new Color(1f, 0.55f, 0.7f), new Color(1f, 0.85f, 0.35f), new Color(0.55f, 0.85f, 1f),
        new Color(0.75f, 0.6f, 1f), new Color(0.55f, 0.95f, 0.65f),
    };

    private const int Order = 40; // In front of the level, Pip and enemies.

    public enum Look { Dot, Sparkle, Square }

    // ------------------------------------------------------------------ Effects

    public static void Sparkle(Vector2 pos, Color color, int count = 12)
    {
        Burst(pos, "Sparkle", Look.Sparkle, color, Color.white, count, new Vector2(1.5f, 3.5f), new Vector2(0.15f, 0.32f),
            new Vector2(0.35f, 0.6f), gravity: -0.1f, radius: 0.3f, spin: 4f);
    }

    public static void Confetti(Vector2 pos, int count = 24)
    {
        var root = Root(pos, "Confetti");
        for (int i = 0; i < PartyColors.Length; i++)
            Emit(root, Look.Square, PartyColors[i], PartyColors[i] * 0.85f, count / PartyColors.Length, new Vector2(3f, 6.5f),
                new Vector2(0.08f, 0.16f), new Vector2(0.8f, 1.2f), gravity: 0.8f, radius: 0.3f, spin: 8f, upward: 3f, coneUp: true);
        Object.Destroy(root, 2f);
    }

    public static void Dust(Vector2 pos, int count = 8, float size = 1f)
    {
        var dust = new Color(1f, 0.95f, 0.9f, 0.6f);
        Burst(pos, "Dust", Look.Dot, dust, new Color(dust.r, dust.g, dust.b, 0.3f), count, new Vector2(0.8f, 2.2f),
            new Vector2(0.3f, 0.55f) * size, new Vector2(0.3f, 0.5f), gravity: -0.05f, radius: 0.3f * size, spin: 0f, flat: true);
    }

    public static void HitSpark(Vector2 pos)
    {
        var root = Root(pos, "HitSpark");
        Emit(root, Look.Dot, Color.white, new Color(1f, 1f, 1f, 0.7f), 2, Vector2.zero, new Vector2(0.7f, 0.9f),
            new Vector2(0.08f, 0.1f), gravity: 0f, radius: 0.01f, spin: 0f);
        Emit(root, Look.Sparkle, Color.white, new Color(1f, 0.95f, 0.6f), 7, new Vector2(3f, 6f), new Vector2(0.12f, 0.22f),
            new Vector2(0.15f, 0.25f), gravity: 0f, radius: 0.05f, spin: 6f);
        Object.Destroy(root, 1f);
    }

    public static void Stars(Vector2 pos)
    {
        Burst(pos, "Stars", Look.Sparkle, new Color(1f, 0.9f, 0.4f), new Color(1f, 0.75f, 0.3f), 10, new Vector2(2.5f, 5f),
            new Vector2(0.2f, 0.35f), new Vector2(0.5f, 0.75f), gravity: 1f, radius: 0.2f, spin: 5f, upward: 1.5f);
    }

    public static void Splat(Vector2 pos, Vector2 normal)
    {
        var cream = new Color(1f, 0.97f, 0.9f);
        var root = Root(pos, "Splat");
        root.transform.up = normal.sqrMagnitude > 0.01f ? (Vector3)normal : Vector3.up;
        Emit(root, Look.Dot, cream, new Color(1f, 0.8f, 0.85f), 12, new Vector2(2f, 4.5f), new Vector2(0.12f, 0.28f),
            new Vector2(0.4f, 0.65f), gravity: 1.5f, radius: 0.1f, spin: 0f, coneUp: true, local: true);
        Object.Destroy(root, 2f);
    }

    public static void Glass(Vector2 pos)
    {
        var glass = new Color(0.8f, 0.92f, 1f);
        var root = Root(pos, "Glass");
        Emit(root, Look.Square, glass, new Color(0.6f, 0.75f, 0.95f), 12, new Vector2(2f, 5f), new Vector2(0.07f, 0.16f),
            new Vector2(0.5f, 0.8f), gravity: 2f, radius: 0.4f, spin: 10f, upward: 1f);
        Emit(root, Look.Sparkle, Color.white, glass, 5, new Vector2(1f, 2f), new Vector2(0.15f, 0.25f),
            new Vector2(0.25f, 0.4f), gravity: 0f, radius: 0.5f, spin: 3f);
        Object.Destroy(root, 2f);
    }

    public static void Shimmer(Vector2 pos)
    {
        var tint = new Color(0.75f, 0.9f, 1f);
        Burst(pos, "Shimmer", Look.Sparkle, Color.white, tint, 16, new Vector2(0.3f, 1f), new Vector2(0.12f, 0.28f),
            new Vector2(0.5f, 0.8f), gravity: -0.6f, radius: 0.6f, spin: 3f, boxHeight: 2f);
    }

    /// <summary>
    /// Tear drops that keep dripping from 'localPos' on 'parent' (they fall in world space).
    /// Returns the particle system so the caller can stop it.
    /// </summary>
    public static ParticleSystem Tears(Transform parent, Vector2 localPos, float perSecond = 6f, int sortingOrder = 8)
    {
        var go = new GameObject("Fx_Tears");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 1f), new Color(0.8f, 0.93f, 1f));
        main.gravityModifier = 0.9f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = perSecond;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone; // A little upward spray that falls back down.
        shape.angle = 35f;
        shape.radius = 0.05f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = MaterialFor(Look.Dot);
        renderer.sortingOrder = sortingOrder;

        ps.Play();
        return ps;
    }

    /// <summary>
    /// Sparkles that keep drifting up around 'parent' (a soft cloud, 'radius' wide). Returned
    /// stopped: call Play() / Stop() on it. Used by BlueSightFx while Blue Sight is on.
    /// </summary>
    public static ParticleSystem Motes(Transform parent, Color color, float radius = 1.2f, float perSecond = 14f, int sortingOrder = Order)
    {
        var go = new GameObject("Fx_Motes");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.24f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
        main.gravityModifier = -0.12f; // Drift upward.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = perSecond;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;

        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        var grow = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, grow);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = MaterialFor(Look.Sparkle);
        renderer.sortingOrder = sortingOrder;
        return ps;
    }

    /// <summary>The material for a particle look, for effects built elsewhere (e.g. BlueSightFx's ring).</summary>
    public static Material SharedMaterial(Look look) => MaterialFor(look);

    // ------------------------------------------------------------------ Building blocks

    private static void Burst(Vector2 pos, string name, Look look, Color a, Color b, int count, Vector2 speed,
        Vector2 size, Vector2 life, float gravity, float radius, float spin, float upward = 0f, bool flat = false,
        float boxHeight = 0f)
    {
        var root = Root(pos, name);
        Emit(root, look, a, b, count, speed, size, life, gravity, radius, spin, upward, flat: flat, boxHeight: boxHeight);
        Object.Destroy(root, 2f);
    }

    private static GameObject Root(Vector2 pos, string name)
    {
        var root = new GameObject("Fx_" + name);
        root.transform.position = pos;
        return root;
    }

    private static void Emit(GameObject parent, Look look, Color a, Color b, int count, Vector2 speed, Vector2 size,
        Vector2 life, float gravity, float radius, float spin, float upward = 0f, bool coneUp = false,
        bool flat = false, bool local = false, float boxHeight = 0f)
    {
        var go = new GameObject(look.ToString());
        go.transform.SetParent(parent.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = gravity;
        main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.maxParticles = count + 4;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, count)) });

        ParticleSystem.ShapeModule shape = ps.shape;
        if (boxHeight > 0f)
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 2f, boxHeight, 0.01f);
        }
        else if (coneUp)
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f); // Point the cone up (local +Y).
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
        }

        if (upward != 0f || flat)
        {
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(flat ? 0.3f : upward, flat ? 0.3f : upward);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }
        if (flat)
        {
            // Dust spreads sideways along the floor more than up.
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.15f;
            limit.limit = 0.5f;
        }

        if (spin > 0f)
        {
            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-spin, spin);
        }

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        ParticleSystem.ColorOverLifetimeModule colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = fade;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = MaterialFor(look);
        renderer.sortingOrder = Order;

        ps.Play();
    }

    // ------------------------------------------------------------------ Materials

    private static Material _dot, _sparkle, _square;

    private static Material MaterialFor(Look look)
    {
        switch (look)
        {
            case Look.Dot: return _dot != null ? _dot : (_dot = Make("FX/FX_SoftCircle"));
            case Look.Sparkle: return _sparkle != null ? _sparkle : (_sparkle = Make("FX/FX_Sparkle"));
            default: return _square != null ? _square : (_square = Make(null));
        }
    }

    private static Material Make(string texturePath)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        var material = new Material(shader) { name = "Fx " + (texturePath ?? "Square") };
        if (texturePath != null)
        {
            Texture2D texture = Resources.Load<Texture2D>(texturePath);
            if (texture != null)
                material.mainTexture = texture;
        }
        return material;
    }
}
