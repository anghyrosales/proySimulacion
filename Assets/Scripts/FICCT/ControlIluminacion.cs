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

    bool emergencia;
    Color emisionOriginal;

    void Awake()
    {
        foreach (Light l in lucesEmergencia) l.enabled = false;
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

    void Update()
    {
        if (!emergencia) return;
        float latido = 0.35f + 0.65f * Mathf.PingPong(Time.time * velocidadLatido, 1f);
        foreach (Light l in lucesEmergencia) l.intensity = intensidadEmergencia * latido;
    }

    public void Configurar(Light[] normales, Light[] emerg, Material tubos, Light s)
    {
        lucesNormales = normales; lucesEmergencia = emerg; materialTubos = tubos; sol = s;
    }
}
