using UnityEngine;

// Al empezar la emergencia se cortan las luces normales (y se apagan los tubos del techo)
// y quedan solo las luces de emergencia, rojas y latiendo.
public class ControlIluminacion : MonoBehaviour
{
    [SerializeField] Light[] lucesNormales;
    [SerializeField] Light[] lucesEmergencia;
    [SerializeField] Material materialTubos;
    [SerializeField] Light sol;
    [SerializeField] float intensidadSolEmergencia = 0.25f;
    [SerializeField] float intensidadEmergencia = 3f;
    [SerializeField] float velocidadLatido = 1.5f;
    [Header("Alarma intermitente")]
    [SerializeField] float segundosPorFase = 0.6f;          // rojo / luz blanca, como una alarma real
    [SerializeField] Color colorBlanco = new Color(1f, 0.95f, 0.85f);
    [SerializeField] UnityEngine.UI.Image destelloPantalla; // velo rojo del HUD en la fase roja
    [SerializeField] float alfaDestello = 0.09f;
    Color colorRojo = Color.red;

    bool emergencia;
    Color emisionOriginal;

    void Awake()
    {
        foreach (Light l in lucesEmergencia) l.enabled = false;
        if (lucesEmergencia.Length > 0) colorRojo = lucesEmergencia[0].color;
        if (destelloPantalla != null) destelloPantalla.enabled = false;
        if (materialTubos != null)
        {
            emisionOriginal = materialTubos.GetColor("_EmissionColor");
        }
    }

    void OnDestroy()
    {
        // El material es un asset: se deja como estaba al salir de Play.
        if (materialTubos != null) materialTubos.SetColor("_EmissionColor", emisionOriginal);
    }

    public void ActivarEmergencia()
    {
        emergencia = true;
        foreach (Light l in lucesNormales) l.enabled = false;
        foreach (Light l in lucesEmergencia) l.enabled = true;
        if (materialTubos != null) materialTubos.SetColor("_EmissionColor", Color.black);
        if (sol != null) sol.intensity = intensidadSolEmergencia;
        RenderSettings.ambientIntensity = 0.35f;
    }

    // Las luces normales siguen cortadas; las de emergencia alternan entre rojo y blanco
    // y la pantalla se tiñe de rojo solo en la fase roja.
    void Update()
    {
        if (!emergencia) return;
        bool faseRoja = Mathf.FloorToInt(Time.time / segundosPorFase) % 2 == 0;
        float latido = 0.6f + 0.4f * Mathf.PingPong(Time.time * velocidadLatido * 2f, 1f);
        foreach (Light l in lucesEmergencia)
        {
            l.color = faseRoja ? colorRojo : colorBlanco;
            l.intensity = intensidadEmergencia * (faseRoja ? latido : 0.8f);
        }
        if (destelloPantalla != null)
        {
            bool activo = GestorSimulacion.Instancia == null || GestorSimulacion.Instancia.EnEmergencia;
            destelloPantalla.enabled = activo;
            Color c = destelloPantalla.color;
            c.a = faseRoja ? alfaDestello : 0f;
            destelloPantalla.color = c;
        }
    }

    public void Configurar(Light[] normales, Light[] emerg, Material tubos, Light s, UnityEngine.UI.Image destello = null)
    {
        lucesNormales = normales; lucesEmergencia = emerg; materialTubos = tubos; sol = s; destelloPantalla = destello;
    }
}
