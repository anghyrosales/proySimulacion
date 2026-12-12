using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ayudas de navegación en pantalla:
// - indica en qué piso está el jugador,
// - avisa cuando hay cerca una persona que necesita ayuda (herida o desorientada),
// - muestra un mapa del piso actual (cámara cenital), que se agranda con la tecla M.
public class NavegacionHUD : MonoBehaviour
{
    [SerializeField] Transform jugador;
    [SerializeField] TMP_Text textoPiso;
    [SerializeField] TMP_Text textoCercania;
    [SerializeField] Camera camaraMapa;
    [SerializeField] RectTransform marcoMapa;
    [SerializeField] Transform marcaJugador;   // flecha roja del mapa: late para que se note
    [SerializeField] float alturaPiso = 3.5f;
    [SerializeField] float radioAviso = 9f;
    [SerializeField] Vector2 tamanoChico = new Vector2(330f, 330f);
    [SerializeField] Vector2 tamanoGrande = new Vector2(820f, 820f);

    int pisoActual = -1;
    int ultimaDistancia = -1;
    PersonaFICCT ultimaPersona;
    bool mapaGrande;

    void Start()
    {
        textoCercania.enabled = false;
        marcoMapa.sizeDelta = tamanoChico;
    }

    void Update()
    {
        ActualizarPiso();
        ActualizarCercania();
        if (marcaJugador != null)
            marcaJugador.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(Time.time * 6f));

        if (Keyboard.current.mKey.wasPressedThisFrame)
        {
            mapaGrande = !mapaGrande;
            marcoMapa.sizeDelta = mapaGrande ? tamanoGrande : tamanoChico;
        }
    }

    void ActualizarPiso()
    {
        int piso = Mathf.Clamp(Mathf.FloorToInt((jugador.position.y + 0.6f) / alturaPiso), 0, 4);
        if (piso == pisoActual) return;
        pisoActual = piso;
        textoPiso.text = piso == 0 ? "PLANTA BAJA" : $"PISO {piso}";
        // La cámara del mapa queda justo debajo del techo del piso: solo ve ese piso.
        Vector3 p = camaraMapa.transform.position;
        camaraMapa.transform.position = new Vector3(p.x, piso * alturaPiso + 3.1f, p.z);
    }

    void ActualizarCercania()
    {
        PersonaFICCT cercana = null;
        float mejor = radioAviso;
        foreach (PersonaFICCT persona in PersonaFICCT.Todas)
        {
            if (!persona.NecesitaAyuda) continue;
            Vector3 d = persona.transform.position - jugador.position;
            if (Mathf.Abs(d.y) > 1.5f) continue;   // solo el mismo piso
            float distancia = d.magnitude;
            if (distancia < mejor)
            {
                mejor = distancia;
                cercana = persona;
            }
        }

        if (cercana == null)
        {
            if (textoCercania.enabled) textoCercania.enabled = false;
            ultimaPersona = null;
            return;
        }

        // Solo se arma el texto cuando cambia algo (evita basura de memoria en cada cuadro).
        int metros = Mathf.CeilToInt(mejor);
        if (cercana == ultimaPersona && metros == ultimaDistancia && textoCercania.enabled) return;
        ultimaPersona = cercana;
        ultimaDistancia = metros;
        textoCercania.enabled = true;
        textoCercania.text = $"¡Persona {cercana.Descripcion} cerca! ({metros} m) - acércate y pulsa E";
    }
}
