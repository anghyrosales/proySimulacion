using System.Linq;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum EstadoSimulacion { Inicio, Normal, Emergencia, Exito, Fracaso }

// El cerebro del simulacro. Un solo script decide en qué etapa estamos:
// Inicio (bienvenida) -> Normal (clases) -> Emergencia (alarma) -> Éxito o Fracaso.
public class GestorSimulacion : MonoBehaviour
{
    public static GestorSimulacion Instancia { get; private set; }

    [Header("Jugador")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] InteractorJugador interactor;
    [SerializeField] LanzadorExtintor lanzador;

    [Header("Tiempos (segundos)")]
    [SerializeField] float segundosHastaIncendio = 20f;    // en estado Normal
    [SerializeField] float segundosAlarmaAutomatica = 25f; // si nadie pulsa la alarma
    [SerializeField] float segundosHastaBloqueo = 45f;     // dentro de la emergencia
    [SerializeField] float tiempoLimite = 300f;

    [Header("HUD")]
    [SerializeField] TMP_Text textoMisiones;
    [SerializeField] RectTransform fondoMisiones;   // cuadro negro transparente; Tab lo pliega
    bool misionesPlegadas;
    [SerializeField] TMP_Text textoReloj;
    [SerializeField] TMP_Text textoAviso;
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text tituloPanel;
    [SerializeField] TMP_Text detallePanel;

    [Header("Eventos")]
    public UnityEvent alIniciarIncendio;
    public UnityEvent alIniciarEmergencia;
    public UnityEvent alBloquearRuta;

    public EstadoSimulacion Estado { get; private set; } = EstadoSimulacion.Inicio;
    public bool EnEmergencia => Estado == EstadoSimulacion.Emergencia;

    // Misiones
    public const int RescatesNecesarios = 3;
    bool misionAlarma;           // el jugador pulsó la alarma (no fue automática)
    int rescatados;              // personas atrapadas/heridas que llegaron con el jugador
    bool guioDesorientada;       // llevó a la persona desorientada
    int fuegosApagados;
    bool llegoPuntoEncuentro;

    float tiempoEstado;          // segundos en el estado actual
    float tiempoEmergencia;
    bool incendioIniciado;
    bool rutaBloqueada;
    bool avisoDerrumbe;
    [SerializeField] float segundosAvisoDerrumbe = 8f;   // aviso antes de que caiga la escalera
    float tiempoAviso;
    int ultimoSegundo = -1;

    void Awake()
    {
        Instancia = this;
    }

    void Start()
    {
        CambiarEstado(EstadoSimulacion.Inicio);
    }

    void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Application.Quit();   // solo hace algo en el ejecutable
        }

        if (Keyboard.current.tabKey.wasPressedThisFrame)
        {
            misionesPlegadas = !misionesPlegadas;
            ActualizarMisiones();
        }

        tiempoEstado += Time.deltaTime;
        ActualizarAviso();

        switch (Estado)
        {
            case EstadoSimulacion.Inicio:
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                    CambiarEstado(EstadoSimulacion.Normal);
                break;

            case EstadoSimulacion.Normal:
                if (!incendioIniciado && tiempoEstado >= segundosHastaIncendio)
                {
                    incendioIniciado = true;
                    alIniciarIncendio.Invoke();
                    Avisar("¡Se detectó humo en el piso 4!\nBusca el pulsador de alarma y actívalo.", 6f);
                }
                if (incendioIniciado && tiempoEstado >= segundosHastaIncendio + segundosAlarmaAutomatica)
                {
                    ActivarAlarma(false);
                }
                break;

            case EstadoSimulacion.Emergencia:
                tiempoEmergencia += Time.deltaTime;
                MostrarReloj(tiempoLimite - tiempoEmergencia);
                if (!avisoDerrumbe && tiempoEmergencia >= segundosHastaBloqueo - segundosAvisoDerrumbe)
                {
                    avisoDerrumbe = true;
                    Avisar($"¡ATENCIÓN! La escalera principal se está agrietando.\nSe derrumbará en {segundosAvisoDerrumbe:F0} segundos: usa la escalera de emergencia.", segundosAvisoDerrumbe - 1f);
                }
                if (!rutaBloqueada && tiempoEmergencia >= segundosHastaBloqueo)
                {
                    rutaBloqueada = true;
                    alBloquearRuta.Invoke();
                    Avisar("¡Derrumbe en la escalera principal!\nUsa la escalera de emergencia.", 6f);
                }
                if (tiempoEmergencia >= tiempoLimite)
                {
                    Terminar(false, "Se acabó el tiempo.");
                }
                break;

            case EstadoSimulacion.Exito:
            case EstadoSimulacion.Fracaso:
                if (Keyboard.current.rKey.wasPressedThisFrame)
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                break;
        }
    }

    void CambiarEstado(EstadoSimulacion nuevo)
    {
        Estado = nuevo;
        tiempoEstado = 0f;
        Debug.Log("Estado del simulacro: " + nuevo);

        bool juega = nuevo == EstadoSimulacion.Normal || nuevo == EstadoSimulacion.Emergencia;
        controlador.enabled = juega;
        interactor.enabled = juega;
        if (lanzador != null) lanzador.enabled = juega;

        panel.SetActive(!juega);
        textoReloj.enabled = nuevo == EstadoSimulacion.Emergencia;
        ActualizarMisiones();

        if (nuevo == EstadoSimulacion.Inicio)
        {
            tituloPanel.text = "SIMULACRO DE INCENDIO - FICCT";
            tituloPanel.color = Color.white;
            detallePanel.text =
                "Estás en clases en el edificio de la FICCT.\n" +
                "Si hay fuego: activa la alarma, rescata a las personas atrapadas\n" +
                "y llega al punto de encuentro en el patio.\n\n" +
                "WASD mover  ·  Shift correr  ·  C/Ctrl agacharse  ·  E usar  ·  M mapa\n" +
                "Clic izquierdo: extintor  ·  Esc salir\n\n" +
                "Pulsa ENTER para empezar";
        }
    }

    // ---------------------------------------------------------------- Llamadas de otros scripts

    // pulsada = true si el jugador usó el pulsador; false si sonó sola.
    public void ActivarAlarma(bool pulsada)
    {
        if (Estado != EstadoSimulacion.Normal) return;

        if (!incendioIniciado)
        {
            incendioIniciado = true;
            alIniciarIncendio.Invoke();
        }
        misionAlarma = pulsada;
        tiempoEmergencia = 0f;
        CambiarEstado(EstadoSimulacion.Emergencia);
        alIniciarEmergencia.Invoke();
        Avisar(pulsada ? "¡Alarma activada! Evacúa el edificio." : "La alarma sonó sola: nadie la activó a tiempo.", 5f);
    }

    public void RegistrarRescate(bool desorientada)
    {
        if (desorientada) guioDesorientada = true;
        else rescatados++;
        ActualizarMisiones();
        Avisar(desorientada ? "Guiaste a una persona desorientada." : $"Persona rescatada ({rescatados}/{RescatesNecesarios}).", 3f);
    }

    public void RegistrarFuegoApagado()
    {
        fuegosApagados++;
        ActualizarMisiones();
        Avisar("¡Apagaste un fuego!", 2.5f);
    }

    public void LlegarPuntoEncuentro()
    {
        if (Estado != EstadoSimulacion.Emergencia) return;
        // Las personas que venían siguiendo al jugador llegan con él: se cuentan como rescatadas.
        foreach (PersonaFICCT p in PersonaFICCT.Todas.ToArray())
            if (p.LoSigue) p.ConfirmarRescate();
        llegoPuntoEncuentro = true;
        Terminar(true, "Llegaste al punto de encuentro.");
    }

    public void Fallar(string motivo)
    {
        if (Estado == EstadoSimulacion.Exito || Estado == EstadoSimulacion.Fracaso) return;
        Terminar(false, motivo);
    }

    public void Avisar(string mensaje, float segundos)
    {
        textoAviso.text = mensaje;
        textoAviso.enabled = true;
        tiempoAviso = segundos;
    }

    // ---------------------------------------------------------------- Final

    void Terminar(bool exito, string motivo)
    {
        CambiarEstado(exito ? EstadoSimulacion.Exito : EstadoSimulacion.Fracaso);

        int evacuadas = 0, total = 0;
        foreach (PersonaFICCT p in PersonaFICCT.Todas)
        {
            total++;
            if (p.EstaASalvo) evacuadas++;
        }

        tituloPanel.text = exito ? "EVACUACIÓN EXITOSA" : "EVACUACIÓN FALLIDA";
        tituloPanel.color = exito ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.95f, 0.3f, 0.3f);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine(motivo);
        sb.AppendLine();
        sb.AppendLine($"Tiempo de evacuación: {tiempoEmergencia:F0} s");
        sb.AppendLine($"Personas rescatadas: {rescatados} / {RescatesNecesarios}" + (guioDesorientada ? "  (+1 guiada)" : ""));
        sb.AppendLine($"Personas en el punto de encuentro: {evacuadas} / {total}");
        sb.AppendLine($"Fuegos apagados: {fuegosApagados}");
        sb.AppendLine();
        sb.AppendLine("Misiones:");
        foreach (string linea in LineasMisiones()) sb.AppendLine(linea);
        sb.AppendLine();
        sb.Append("Pulsa R para reiniciar  ·  Esc para salir");
        detallePanel.text = sb.ToString();
    }

    // ---------------------------------------------------------------- HUD

    List<string> LineasMisiones()
    {
        return new List<string>
        {
            Linea(misionAlarma, "Activar el pulsador de alarma"),
            Linea(rescatados >= RescatesNecesarios, $"Rescatar personas atrapadas ({rescatados}/{RescatesNecesarios})"),
            Linea(guioDesorientada, "Guiar a la persona desorientada"),
            Linea(fuegosApagados > 0, "Apagar un fuego pequeño (opcional)"),
            Linea(llegoPuntoEncuentro, "Llegar al punto de encuentro"),
        };
    }

    // Cumplida: [x] y en verde.
    static string Linea(bool cumplida, string texto) =>
        cumplida ? $"<color=#5CFF7A>[x] {texto}</color>" : $"[  ] {texto}";

    void ActualizarMisiones()
    {
        if (textoMisiones == null) return;
        if (misionesPlegadas)
            textoMisiones.text = "MISIONES  <size=70%><color=#BBBBBB>(Tab: mostrar)</color></size>";
        else
            textoMisiones.text = "MISIONES  <size=70%><color=#BBBBBB>(Tab: ocultar)</color></size>\n" + string.Join("\n", LineasMisiones());
        if (fondoMisiones != null)
            fondoMisiones.sizeDelta = new Vector2(fondoMisiones.sizeDelta.x, misionesPlegadas ? 52f : 250f);
    }

    // Solo arma el texto cuando cambia el segundo: evita generar basura en cada cuadro.
    void MostrarReloj(float restante)
    {
        int segundo = Mathf.CeilToInt(Mathf.Max(0f, restante));
        if (segundo == ultimoSegundo) return;
        ultimoSegundo = segundo;
        textoReloj.text = $"Tiempo: {segundo / 60}:{segundo % 60:00}";
    }

    void ActualizarAviso()
    {
        if (tiempoAviso <= 0f) return;
        tiempoAviso -= Time.deltaTime;
        if (tiempoAviso <= 0f) textoAviso.enabled = false;
    }
}
