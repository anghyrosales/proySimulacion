using UnityEngine;

// Un foco de fuego del incendio. Está apagado hasta que el GestorIncendio lo enciende.
// Crece con el tiempo. Los pequeños se apagan con el extintor; los grandes no,
// y además cortan el paso (NavMeshObstacle con carve).
public class FocoFuego : MonoBehaviour
{
    [SerializeField] bool grande;
    [SerializeField] float vida = 4f;              // segundos de extintor para apagarlo
    [SerializeField] float escalaInicial = 0.5f;
    [SerializeField] float escalaMaxima = 1.3f;
    [SerializeField] float segundosHastaMaximo = 40f;
    [SerializeField] float danoPorSegundo = 16f;

    [Header("Partes")]
    [SerializeField] ParticleSystem[] particulas;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
    [SerializeField] GameObject bloqueo;          // obstáculo para el NavMesh (solo grandes)

    // Avisa cuando alguien apaga un fuego (el extintor en mano se descarta).
    public static event System.Action AlApagarse;

    public bool Encendido { get; private set; }
    public bool Grande => grande;

    float vidaActual;
    Transform marcaMapa;   // punto rojo en el mapa, visible solo mientras arde
    float intensidadLuz;
    SaludJugador jugadorDentro;

    // Aro verde que parpadea en el piso cuando el jugador tiene extintor (solo fuegos pequeños).
    LineRenderer aroApagable;
    const int puntosAro = 32;

    void Awake()
    {
        vidaActual = vida;
        marcaMapa = transform.Find("MarcaMapa");
        if (marcaMapa != null) marcaMapa.gameObject.SetActive(false);
        if (luz != null) { intensidadLuz = luz.intensity; luz.enabled = false; }
        foreach (ParticleSystem p in particulas) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (bloqueo != null) bloqueo.SetActive(false);
        transform.localScale = Vector3.one * escalaInicial;
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
        if (!grande) CrearAro();
    }

    void CrearAro()
    {
        GameObject go = new GameObject("AroApagable");
        go.transform.SetParent(transform, false);
        aroApagable = go.AddComponent<LineRenderer>();
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        aroApagable.material = new Material(sh);
        aroApagable.useWorldSpace = true;
        aroApagable.loop = true;
        aroApagable.positionCount = puntosAro;
        aroApagable.widthMultiplier = 0.09f;
        aroApagable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        aroApagable.receiveShadows = false;
        aroApagable.enabled = false;
    }

    void ActualizarAro()
    {
        if (aroApagable == null) return;
        bool ver = Encendido && LanzadorExtintor.Equipado;
        aroApagable.enabled = ver;
        if (!ver) return;

        float t = Time.time;
        float brillo = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 4f));
        Color c = new Color(0.2f, 1f, 0.4f) * brillo; c.a = 1f;
        aroApagable.startColor = aroApagable.endColor = c;
        aroApagable.material.SetColor("_BaseColor", c);
        aroApagable.material.color = c;
        aroApagable.widthMultiplier = 0.06f + 0.05f * brillo;

        float radio = 0.9f * transform.localScale.x + 0.35f;
        Vector3 centro = transform.position + Vector3.up * 0.05f;
        for (int i = 0; i < puntosAro; i++)
        {
            float ang = i * Mathf.PI * 2f / puntosAro;
            aroApagable.SetPosition(i, centro + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radio);
        }
    }

    public void Encender()
    {
        if (Encendido || vidaActual <= 0f) return;
        Encendido = true;
        foreach (ParticleSystem p in particulas) p.Play(true);
        if (luz != null) luz.enabled = true;
        if (sonido != null) sonido.Play();
        if (bloqueo != null) bloqueo.SetActive(true);
        foreach (Collider c in GetComponents<Collider>()) c.enabled = true;
        if (marcaMapa != null) marcaMapa.gameObject.SetActive(true);
    }

    void Update()
    {
        ActualizarAro();
        if (!Encendido) return;

        // Crece hasta su tamaño máximo.
        float paso = (escalaMaxima - escalaInicial) / segundosHastaMaximo * Time.deltaTime;
        float escala = Mathf.MoveTowards(transform.localScale.x, escalaMaxima, paso);
        transform.localScale = Vector3.one * escala;

        if (marcaMapa != null)
            marcaMapa.position = new Vector3(transform.position.x, transform.position.y + 2.3f, transform.position.z);

        if (luz != null)
        {
            float parpadeo = 0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 8f, transform.position.x);
            // Con extintor en mano, los fuegos apagables destellan más fuerte.
            if (!grande && LanzadorExtintor.Equipado) parpadeo *= 1f + 1.2f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
            luz.intensity = intensidadLuz * parpadeo;
        }

        if (jugadorDentro != null)
            jugadorDentro.Quemar(danoPorSegundo);
    }

    // La llama el extintor en cada cuadro que el chorro toca este fuego.
    public void RecibirExtintor(float segundos)
    {
        if (!Encendido || grande) return;
        vidaActual -= segundos;
        transform.localScale *= 1f - 0.4f * segundos;  // se achica mientras lo apagan
        if (vidaActual <= 0f) Apagar();
    }

    void Apagar()
    {
        Encendido = false;
        jugadorDentro = null;
        foreach (ParticleSystem p in particulas) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (luz != null) luz.enabled = false;
        if (sonido != null) sonido.Stop();
        if (bloqueo != null) bloqueo.SetActive(false);
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
        if (marcaMapa != null) marcaMapa.gameObject.SetActive(false);
        if (GestorSimulacion.Instancia != null) GestorSimulacion.Instancia.RegistrarFuegoApagado();
        AlApagarse?.Invoke();
    }

    void OnTriggerEnter(Collider otro)
    {
        SaludJugador s = otro.GetComponent<SaludJugador>();
        if (s != null) jugadorDentro = s;
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<SaludJugador>() != null) jugadorDentro = null;
    }

    public void Configurar(bool esGrande, ParticleSystem[] ps, Light l, AudioSource s, GameObject obst)
    {
        grande = esGrande; particulas = ps; luz = l; sonido = s; bloqueo = obst;
        if (grande) { escalaInicial = 0.9f; escalaMaxima = 1.8f; danoPorSegundo = 30f; }
    }
}
