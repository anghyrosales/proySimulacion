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
    [SerializeField] float danoPorSegundo = 25f;

    [Header("Partes")]
    [SerializeField] ParticleSystem[] particulas;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
    [SerializeField] GameObject bloqueo;          // obstáculo para el NavMesh (solo grandes)

    public bool Encendido { get; private set; }
    public bool Grande => grande;

    float vidaActual;
    Transform marcaMapa;   // punto rojo en el mapa, visible solo mientras arde
    float intensidadLuz;
    SaludJugador jugadorDentro;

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
        if (!Encendido) return;

        // Crece hasta su tamaño máximo.
        float paso = (escalaMaxima - escalaInicial) / segundosHastaMaximo * Time.deltaTime;
        float escala = Mathf.MoveTowards(transform.localScale.x, escalaMaxima, paso);
        transform.localScale = Vector3.one * escala;

        if (marcaMapa != null)
            marcaMapa.position = new Vector3(transform.position.x, transform.position.y + 2.3f, transform.position.z);

        if (luz != null)
            luz.intensity = intensidadLuz * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 8f, transform.position.x));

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
        if (grande) { escalaInicial = 0.9f; escalaMaxima = 1.8f; danoPorSegundo = 45f; }
    }
}
