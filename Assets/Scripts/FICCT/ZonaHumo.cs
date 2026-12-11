using UnityEngine;

// Capa de humo pegada al techo que baja poco a poco. Si la cabeza del jugador
// queda dentro del humo pierde vida rápido; agachado (cabeza por debajo) pierde mucho menos.
[RequireComponent(typeof(BoxCollider))]
public class ZonaHumo : MonoBehaviour
{
    [SerializeField] float danoDePie = 2.5f;      // vida por segundo con la cabeza en el humo
    [SerializeField] float danoAgachado = 0.3f;   // vida por segundo agachado bajo el humo
    [SerializeField] float alturaFinal = 1.5f;    // a qué altura (desde el piso) llega la capa
    [SerializeField] float segundosParaBajar = 45f;
    [SerializeField] Renderer visual;

    BoxCollider caja;
    float techo, piso, bordeInferior;
    bool activa;
    SaludJugador jugador;
    ControladorPrimeraPersona controlador;
    Camera camara;

    void Awake()
    {
        caja = GetComponent<BoxCollider>();
        caja.isTrigger = true;
        Bounds b = caja.bounds;
        techo = b.max.y;
        piso = b.min.y;
        bordeInferior = techo - 0.2f;
        if (visual != null) visual.enabled = false;
    }

    public void Activar()
    {
        activa = true;
        if (visual != null) visual.enabled = true;
    }

    void Update()
    {
        if (!activa) return;

        float objetivo = piso + alturaFinal;
        bordeInferior = Mathf.MoveTowards(bordeInferior, objetivo, (techo - objetivo) / segundosParaBajar * Time.deltaTime);
        if (visual != null)
        {
            Transform v = visual.transform;
            v.position = new Vector3(v.position.x, (techo + bordeInferior) / 2f, v.position.z);
            v.localScale = new Vector3(v.localScale.x, techo - bordeInferior, v.localScale.z);
        }

        if (jugador == null) return;
        bool cabezaEnHumo = camara.transform.position.y > bordeInferior;
        jugador.RespirarHumo(cabezaEnHumo ? danoDePie : danoAgachado, cabezaEnHumo);
    }

    void OnTriggerEnter(Collider otro)
    {
        SaludJugador s = otro.GetComponent<SaludJugador>();
        if (s == null) return;
        jugador = s;
        controlador = s.GetComponent<ControladorPrimeraPersona>();
        camara = s.GetComponentInChildren<Camera>();
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<SaludJugador>() != null) jugador = null;
    }

    public void Configurar(Renderer r) { visual = r; }
}
