using TMPro;
using UnityEngine;
using UnityEngine.UI;

// La vida del jugador. El fuego lo quema (pierde vida y ve llamas) y el humo lo asfixia:
// de pie pierde vida rápido, agachado mucho menos. Si la vida llega a 0, el simulacro falla.
public class SaludJugador : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 100f;
    [SerializeField] float danoPorSegundo = 20f;
    [SerializeField] float segundosEnLlamas = 2f;   // sigue ardiendo un rato después de salir del fuego

    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Slider barraVida;
    [SerializeField] TMP_Text textoVida;   // porcentaje encima de la barra
    [SerializeField] Image pantallaRoja;
    [SerializeField] ParticleSystem llamasEnVista;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] GameObject mensajeFinal;

    float vida;
    float tiempoEnLlamas;     // segundos que le quedan ardiendo
    float danoFuegoActual;
    float danoHumo;           // vida por segundo que le quita el humo en este cuadro
    bool humoDePie;
    bool derrotado;

    public float Vida => vida;

    void Start()
    {
        vida = vidaMaxima;
        barraVida.maxValue = vidaMaxima;
        barraVida.value = vida;
        ActualizarTexto();
        if (mensajeFinal != null) mensajeFinal.SetActive(false);
    }

    // Lo llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender() { Quemar(danoPorSegundo); }

    public void Quemar(float dps)
    {
        tiempoEnLlamas = segundosEnLlamas;
        danoFuegoActual = Mathf.Max(danoFuegoActual, dps);
    }

    // Lo llama una zona de humo en cada cuadro mientras el jugador está adentro.
    public void RespirarHumo(float dps, bool dePie)
    {
        danoHumo = Mathf.Max(danoHumo, dps);
        humoDePie |= dePie;
    }

    void Update()
    {
        if (derrotado) return;

        bool ardiendo = tiempoEnLlamas > 0f;
        float dano = danoHumo;
        if (ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            dano += danoFuegoActual;
        }
        else
        {
            danoFuegoActual = 0f;
        }

        if (dano > 0f)
        {
            // Time.deltaTime hace que se pierda "dano" vida en cada segundo.
            vida -= dano * Time.deltaTime;
            barraVida.value = vida;
            ActualizarTexto();
            if (vida <= 0f)
            {
                Perder(ardiendo ? "Te quemaste en el incendio." : "Respiraste demasiado humo.");
                return;
            }
        }

        MostrarDano(ardiendo, humoDePie && danoHumo > 0f);
        danoHumo = 0f;
        humoDePie = false;
    }

    void ActualizarTexto()
    {
        if (textoVida != null) textoVida.text = $"{Mathf.CeilToInt(Mathf.Max(0f, vida) / vidaMaxima * 100f)}%";
    }

    // Inhaladores.
    public void Curar(float cantidad)
    {
        if (derrotado) return;
        vida = Mathf.Min(vidaMaxima, vida + cantidad);
        barraVida.value = vida;
        ActualizarTexto();
    }

    // Golpes de una sola vez (saltar del balcón).
    public void RecibirDano(float cantidad)
    {
        if (derrotado) return;
        vida -= cantidad;
        barraVida.value = vida;
        ActualizarTexto();
        if (vida <= 0f) Perder("Perdiste toda la vida.");
    }

    void MostrarDano(bool ardiendo, bool ahogandose)
    {
        // Cuanta menos vida, más roja la pantalla. Mientras arde o respira humo, además titila.
        // Suave para no tapar la vista: como máximo ≈ 0,35 de opacidad.
        float alfa = (1f - vida / vidaMaxima) * 0.2f;
        if (ardiendo) alfa += 0.07f + Mathf.PingPong(Time.time * 2f, 0.07f);
        else if (ahogandose) alfa += Mathf.PingPong(Time.time, 0.05f);
        Color color = pantallaRoja.color;
        color.a = alfa;
        pantallaRoja.color = color;

        if (ardiendo && !llamasEnVista.isPlaying)
        {
            llamasEnVista.Play();
            sonidoQuemadura.Play();
        }
        else if (!ardiendo && llamasEnVista.isPlaying)
        {
            llamasEnVista.Stop();
            sonidoQuemadura.Stop();
        }
    }

    public void Perder(string motivo)
    {
        if (derrotado) return;
        derrotado = true;
        vida = 0f;
        barraVida.value = 0f;
        ActualizarTexto();
        llamasEnVista.Stop();
        sonidoQuemadura.Stop();
        Debug.Log(motivo);
        if (GestorSimulacion.Instancia != null) GestorSimulacion.Instancia.Fallar(motivo);
    }
}
