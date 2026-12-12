using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Una persona del edificio que se mueve con NavMesh.
// Normal: antes de la alarma pasea entre el pasillo y las aulas; con la alarma evacúa.
// Desorientada: con la alarma se queda quieta hasta que el jugador la guía (E).
// Atrapada: herida o atrapada desde el principio; con E sigue al jugador hasta la salida.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaFICCT : Interactuable
{
    public enum Tipo { Normal, Desorientada, Atrapada }
    enum Estado { Rutina, Evacuando, Quieta, Siguiendo, ASalvo }

    public static readonly List<PersonaFICCT> Todas = new List<PersonaFICCT>();

    [Header("Comportamiento")]
    [SerializeField] Tipo tipo = Tipo.Normal;
    [SerializeField] Transform[] puntosRutina;       // aulas y pasillo de su piso
    [SerializeField] Transform salidaPreferida;      // escalera principal o de emergencia
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] float radioPuntoEncuentro = 5f;
    [SerializeField] float pausaMin = 2f, pausaMax = 6f;
    [SerializeField] float intervaloRuta = 0.5f;     // cada cuánto se vuelve a pedir la ruta

    [Header("Animación simple")]
    [SerializeField] Transform cuerpo;
    [SerializeField] float alturaRebote = 0.1f;
    [SerializeField] float pasosPorSegundo = 3f;

    NavMeshAgent agente;
    Estado estado;
    Transform jugador;
    Vector3 posCuerpo;
    Vector3 escalaCuerpo = Vector3.one;
    Transform piernaI, piernaD, brazoI, brazoD;   // pivotes de la figura (pueden no existir)
    Quaternion rotBrazoI, rotBrazoD;
    float fasePaso;
    Vector3 destinoFinal;
    float relojRuta;
    float relojPausa;
    float velocidadBase;

    public bool EstaASalvo => estado == Estado.ASalvo;

    // Para el aviso de "persona cerca": heridas siempre; desorientada cuando ya empezó la emergencia.
    public bool NecesitaAyuda =>
        tipo != Tipo.Normal && estado != Estado.Siguiendo && estado != Estado.ASalvo &&
        (tipo == Tipo.Atrapada || (GestorSimulacion.Instancia != null && GestorSimulacion.Instancia.EnEmergencia));

    public string Descripcion => tipo == Tipo.Atrapada ? "herida" : "desorientada";

    public override bool PuedeInteractuar =>
        tipo != Tipo.Normal && (estado == Estado.Quieta || estado == Estado.Rutina) &&
        GestorSimulacion.Instancia != null && GestorSimulacion.Instancia.EnEmergencia;

    public override string TextoIndicacion => tipo == Tipo.Atrapada ? "E: Ayudar a salir" : "E: Guiar a la salida";
    public override string MotivoBloqueo =>
        estado == Estado.Siguiendo ? "Te está siguiendo" :
        tipo == Tipo.Atrapada ? "Persona herida (ayúdala cuando suene la alarma)" : "";

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        velocidadBase = agente.speed;
        if (cuerpo != null)
        {
            posCuerpo = cuerpo.localPosition; escalaCuerpo = cuerpo.localScale;
            piernaI = cuerpo.Find("PivotePiernaI"); piernaD = cuerpo.Find("PivotePiernaD");
            brazoI = cuerpo.Find("PivoteBrazoI"); brazoD = cuerpo.Find("PivoteBrazoD");
            if (brazoI != null) rotBrazoI = brazoI.localRotation;
            if (brazoD != null) rotBrazoD = brazoD.localRotation;
        }
        fasePaso = Random.Range(0f, 10f);
    }

    void OnEnable() { Todas.Add(this); }
    void OnDisable() { Todas.Remove(this); }

    void Start()
    {
        GameObject j = GameObject.FindGameObjectWithTag("Player");
        if (j == null) j = GameObject.Find("Jugador");
        if (j != null) jugador = j.transform;

        // El jugador puede atravesar a las personas (para que no le tapen puertas ni pasillos).
        if (j != null)
            foreach (Collider cj in j.GetComponentsInChildren<Collider>())
                foreach (Collider cp in GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(cj, cp, true);

        // Cada persona llega a un lugar distinto del punto de encuentro.
        Vector2 azar = Random.insideUnitCircle * (radioPuntoEncuentro * 0.7f);
        destinoFinal = puntoEncuentro.position + new Vector3(azar.x, 0f, azar.y);

        if (tipo == Tipo.Atrapada)
        {
            estado = Estado.Quieta;
            agente.isStopped = true;
            if (cuerpo != null) cuerpo.localScale = Vector3.Scale(escalaCuerpo, new Vector3(1f, 0.55f, 1f));  // agachada / herida
        }
        else
        {
            estado = Estado.Rutina;
            relojPausa = Random.Range(0f, pausaMax);
        }
    }

    // La llama el evento "Al Iniciar Emergencia".
    public void Evacuar()
    {
        if (estado != Estado.Rutina) return;

        if (tipo == Tipo.Desorientada)
        {
            estado = Estado.Quieta;
            agente.ResetPath();
            agente.isStopped = true;
            return;
        }

        estado = Estado.Evacuando;
        agente.speed = velocidadBase * 1.4f;   // en la emergencia todos apuran el paso
        relojRuta = 0f;
    }

    public override void Interactuar()
    {
        if (!PuedeInteractuar) return;
        estado = Estado.Siguiendo;
        agente.isStopped = false;
        agente.speed = tipo == Tipo.Atrapada ? 2.6f : 3.2f;   // los heridos van algo más lento
        agente.stoppingDistance = 1.6f;
        if (cuerpo != null) cuerpo.localScale = escalaCuerpo;
        GestorSimulacion.Instancia.Avisar(tipo == Tipo.Atrapada ? "La persona herida te sigue." : "La persona te sigue.", 2.5f);
    }

    void Update()
    {
        switch (estado)
        {
            case Estado.Rutina: Rutina(); break;
            case Estado.Evacuando: Evacuando(); break;
            case Estado.Siguiendo: Siguiendo(); break;
        }
        Rebote();
    }

    void Rutina()
    {
        if (puntosRutina == null || puntosRutina.Length == 0) return;
        if (agente.pathPending || agente.remainingDistance > agente.stoppingDistance + 0.1f) return;

        relojPausa -= Time.deltaTime;
        if (relojPausa > 0f) return;

        Transform siguiente = puntosRutina[Random.Range(0, puntosRutina.Length)];
        Vector2 azar = Random.insideUnitCircle * 1.2f;
        agente.SetDestination(siguiente.position + new Vector3(azar.x, 0f, azar.y));
        relojPausa = Random.Range(pausaMin, pausaMax);
    }

    void Evacuando()
    {
        relojRuta -= Time.deltaTime;
        if (relojRuta > 0f) return;
        relojRuta = intervaloRuta;

        // Primero la salida que prefiere; si esa ruta queda cortada (derrumbe, fuego),
        // la olvida y deja que el NavMesh busque otro camino al punto de encuentro.
        if (salidaPreferida != null)
        {
            agente.SetDestination(salidaPreferida.position);
            if (!agente.pathPending && agente.pathStatus != NavMeshPathStatus.PathComplete)
            {
                salidaPreferida = null;
            }
            else if (Vector3.Distance(transform.position, salidaPreferida.position) < 1.5f)
            {
                salidaPreferida = null;
            }
            return;
        }

        agente.SetDestination(destinoFinal);
        if (Vector3.Distance(transform.position, puntoEncuentro.position) < radioPuntoEncuentro)
        {
            LlegarASalvo();
        }
    }

    void Siguiendo()
    {
        relojRuta -= Time.deltaTime;
        if (relojRuta > 0f) return;
        relojRuta = 0.25f;

        if (jugador != null) agente.SetDestination(jugador.position);

        if (Vector3.Distance(transform.position, puntoEncuentro.position) < radioPuntoEncuentro + 2f)
        {
            ConfirmarRescate();
        }
    }

    // True mientras sigue al jugador.
    public bool LoSigue => estado == Estado.Siguiendo;

    // Cuenta el rescate (lo llama ella misma al llegar, o el gestor cuando el jugador entra a la zona segura).
    public void ConfirmarRescate()
    {
        if (estado != Estado.Siguiendo) return;
        GestorSimulacion.Instancia.RegistrarRescate(tipo == Tipo.Desorientada);
        agente.stoppingDistance = 0.3f;
        LlegarASalvo();
    }

    void LlegarASalvo()
    {
        estado = Estado.ASalvo;
        agente.SetDestination(destinoFinal);
    }

    void Rebote()
    {
        if (cuerpo == null) return;
        float rapidez = estado == Estado.Quieta || agente.speed <= 0f ? 0f : Mathf.Clamp01(agente.velocity.magnitude / agente.speed);
        float ciclo = (Time.time + fasePaso) * pasosPorSegundo * Mathf.PI;
        float rebote = Mathf.Abs(Mathf.Sin(ciclo)) * alturaRebote * rapidez;
        cuerpo.localPosition = posCuerpo + Vector3.up * rebote;

        // Piernas y brazos se balancean al caminar (opuestos entre sí).
        float giro = Mathf.Sin(ciclo) * 32f * rapidez;
        if (piernaI != null) piernaI.localRotation = Quaternion.Euler(giro, 0f, 0f);
        if (piernaD != null) piernaD.localRotation = Quaternion.Euler(-giro, 0f, 0f);
        bool siguiendoHerida = tipo == Tipo.Atrapada && estado == Estado.Quieta;
        if (brazoI != null) brazoI.localRotation = rotBrazoI * Quaternion.Euler(siguiendoHerida ? -70f : -giro, 0f, 0f);
        if (brazoD != null) brazoD.localRotation = rotBrazoD * Quaternion.Euler(siguiendoHerida ? -70f : giro, 0f, 0f);
    }

    // Para el script de armado de la escena.
    public void Configurar(Tipo t, Transform[] rutina, Transform salida, Transform encuentro, Transform modelo)
    {
        tipo = t; puntosRutina = rutina; salidaPreferida = salida; puntoEncuentro = encuentro; cuerpo = modelo;
        textoIndicacion = TextoIndicacion;
    }
}
