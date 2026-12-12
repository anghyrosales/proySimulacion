using UnityEngine;

// Flecha brillante que flota y gira sobre algo importante: extintores, el pulsador de alarma
// y las personas que hay que rescatar. Se oculta sola cuando ya no hace falta.
public class IndicadorFlotante : MonoBehaviour
{
    public enum Condicion { MientrasExista, AntesDeLaAlarma, PersonaNecesitaAyuda }

    [SerializeField] Transform objetivo;
    [SerializeField] Condicion condicion;
    [SerializeField] float altura = 1f;
    [SerializeField] GameObject visual;

    PersonaFICCT persona;

    void Start()
    {
        if (objetivo != null) persona = objetivo.GetComponent<PersonaFICCT>();
    }

    void LateUpdate()
    {
        bool ver = objetivo != null && objetivo.gameObject.activeInHierarchy;
        if (ver && condicion == Condicion.AntesDeLaAlarma)
        {
            GestorSimulacion g = GestorSimulacion.Instancia;
            ver = g == null || g.Estado == EstadoSimulacion.Normal || g.Estado == EstadoSimulacion.Inicio;
        }
        if (ver && condicion == Condicion.PersonaNecesitaAyuda)
            ver = persona != null && persona.NecesitaAyuda;

        if (visual.activeSelf != ver) visual.SetActive(ver);
        if (!ver) return;

        // Sube y baja suave, y gira para llamar la atención.
        float t = Time.time;
        transform.position = objetivo.position + Vector3.up * (altura + Mathf.Sin(t * 3f) * 0.15f);
        transform.rotation = Quaternion.Euler(0f, t * 120f, 0f);
        // Late (crece y se achica) para llamar más la atención.
        transform.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(t * 6f));
    }

    public void Configurar(Transform obj, Condicion c, float alto, GameObject vis)
    {
        objetivo = obj; condicion = c; altura = alto; visual = vis;
    }
}
