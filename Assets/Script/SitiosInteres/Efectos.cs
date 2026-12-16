using UnityEngine;

// Material y partículas que comparten el humo, el polvo del tornado, las cuerdas y los aros
public static class Efectos
{
    private static Material _material;
    private static Material _materialSuave;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar()
    {
        _material = null;
        _materialSuave = null;
    }

    // Sprites/Default pinta el color del vértice y no depende de luces ni del pipeline
    public static Material Material
    {
        get
        {
            if (_material == null) _material = new Material(Shader.Find("Sprites/Default"));
            return _material;
        }
    }

    // Lo mismo, con una bola de borde difuminado: para partículas
    private static Material MaterialSuave
    {
        get
        {
            if (_materialSuave != null) return _materialSuave;

            const int n = 64;
            Texture2D textura = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            Color32[] pixeles = new Color32[n * n];
            for (int i = 0; i < pixeles.Length; i++)
            {
                float dx = (i % n + 0.5f) / n * 2f - 1f;
                float dy = (i / n + 0.5f) / n * 2f - 1f;
                float alfa = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 1.6f));
                pixeles[i] = new Color32(255, 255, 255, (byte)(alfa * 255f));
            }
            textura.SetPixels32(pixeles);
            textura.Apply();

            _materialSuave = new Material(Shader.Find("Sprites/Default")) { mainTexture = textura };
            return _materialSuave;
        }
    }

    // Columna de humo o polvo: sale de un círculo, sube, crece y se desvanece
    public static ParticleSystem Humo(Transform padre, Vector3 posicionLocal, Color color, float porSegundo, float vida,
                                      float subida, float tamano, float radio)
    {
        GameObject objeto = new GameObject("Humo");
        objeto.SetActive(false);   // se configura antes de que empiece a emitir
        objeto.transform.SetParent(padre, false);
        objeto.transform.localPosition = posicionLocal;
        objeto.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem sistema = objeto.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule principal = sistema.main;
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(vida * 0.7f, vida * 1.3f);
        principal.startSpeed = new ParticleSystem.MinMaxCurve(subida * 0.7f, subida * 1.3f);
        principal.startSize = new ParticleSystem.MinMaxCurve(tamano * 0.7f, tamano * 1.3f);
        principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        principal.startColor = color;
        principal.maxParticles = Mathf.CeilToInt(porSegundo * vida * 1.5f);

        ParticleSystem.EmissionModule emision = sistema.emission;
        emision.rateOverTime = porSegundo;

        ParticleSystem.ShapeModule forma = sistema.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 12f;
        forma.radius = radio;

        ParticleSystem.SizeOverLifetimeModule crece = sistema.sizeOverLifetime;
        crece.enabled = true;
        crece.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.8f));

        ParticleSystem.ColorOverLifetimeModule desvanece = sistema.colorOverLifetime;
        desvanece.enabled = true;
        Gradient degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        desvanece.color = degradado;

        ParticleSystemRenderer render = objeto.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = MaterialSuave;
        render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        render.receiveShadows = false;

        objeto.SetActive(true);
        return sistema;
    }
}
