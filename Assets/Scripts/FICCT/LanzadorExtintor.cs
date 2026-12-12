using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Va en el jugador. Cuando tiene un extintor, con clic izquierdo lanza un chorro:
// un raycast hacia adelante que apaga los fuegos pequeños que toca, y partículas para verlo.
public class LanzadorExtintor : MonoBehaviour
{
    [SerializeField] Camera camara;
    [SerializeField] ParticleSystem chorro;
    [SerializeField] GameObject modeloEnMano;
    [SerializeField] TMP_Text textoCarga;
    [SerializeField] float alcance = 5f;
    [SerializeField] float cargaSegundos = 12f;

    bool tieneExtintor;
    float carga;

    // Los fuegos lo consultan para parpadear cuando el jugador puede apagarlos.
    public static bool Equipado { get; private set; }
    public static float Alcance { get; private set; } = 5f;

    // Línea de alcance: va desde la boquilla hasta el máximo del chorro, con un aro al final.
    LineRenderer linea;
    LineRenderer aro;
    const int puntosAro = 28;

    public void Equipar()
    {
        tieneExtintor = true;
        Equipado = true;
        carga = cargaSegundos;
        if (modeloEnMano != null) modeloEnMano.SetActive(true);
        ActualizarTexto();
        GestorSimulacion.Instancia.Avisar("Extintor listo: mantén clic izquierdo.\nLa línea marca el alcance; los fuegos con aro verde se pueden apagar.", 4f);
    }

    // En Awake (no en Start): el gestor apaga este componente al iniciar y Start no llegaría a correr.
    void Awake()
    {
        if (modeloEnMano != null) modeloEnMano.SetActive(false);
        if (textoCarga != null) textoCarga.enabled = false;
        Equipado = false;
        Alcance = alcance;
        CrearGuia();
    }

    void OnDestroy() { Equipado = false; }

    void OnEnable() { FocoFuego.AlApagarse += FuegoApagado; }

    // Después de apagar un fuego el extintor queda vacío y se deja de mostrar.
    void FuegoApagado()
    {
        if (!tieneExtintor) return;
        tieneExtintor = false;
        Equipado = false;
        carga = 0f;
        if (chorro != null) chorro.Stop();
        if (modeloEnMano != null) modeloEnMano.SetActive(false);
        if (textoCarga != null) textoCarga.enabled = false;
        MostrarGuia(false);
        GestorSimulacion.Instancia.Avisar("¡Fuego apagado! El extintor quedó vacío.\nBusca otro gabinete si necesitas apagar más.", 3.5f);
    }

    void CrearGuia()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material mat = new Material(sh);

        linea = NuevaLinea("LineaAlcance", mat, 1f);
        linea.startWidth = 0.006f;
        linea.endWidth = 0.035f;
        linea.positionCount = 2;
        aro = NuevaLinea("AroAlcance", mat, 0.03f);
        aro.positionCount = puntosAro;
        aro.loop = true;
        MostrarGuia(false);
    }

    LineRenderer NuevaLinea(string nombre, Material mat, float ancho)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        LineRenderer l = go.AddComponent<LineRenderer>();
        l.sharedMaterial = mat;
        l.useWorldSpace = true;
        l.widthMultiplier = ancho;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    void MostrarGuia(bool ver)
    {
        if (linea != null) linea.enabled = ver;
        if (aro != null) aro.enabled = ver;
    }

    // Dibuja hasta dónde llega el chorro. Verde si apunta a un fuego que se puede apagar,
    // rojo si es un fuego grande, blanco si no hay fuego al alcance.
    void ActualizarGuia()
    {
        bool ver = tieneExtintor && carga > 0f;
        MostrarGuia(ver);
        if (!ver || camara == null) return;

        Transform c = camara.transform;
        Vector3 inicio = c.position + c.forward * 0.6f - c.up * 0.25f + c.right * 0.18f;
        float distancia = alcance;
        Color color = new Color(0.3f, 0.85f, 1f);   // celeste: nada que apagar al alcance

        RaycastHit[] golpes = Physics.SphereCastAll(new Ray(c.position, c.forward), 0.4f, alcance, ~0, QueryTriggerInteraction.Collide);
        float paredMasCerca = alcance;
        foreach (RaycastHit g in golpes)
        {
            FocoFuego f = g.collider.GetComponentInParent<FocoFuego>();
            if (f != null && f.Encendido) color = f.Grande ? new Color(1f, 0.25f, 0.2f) : new Color(0.2f, 1f, 0.35f);
            else if (!g.collider.isTrigger && g.distance > 0f && g.distance < paredMasCerca
                     && g.collider.GetComponentInParent<PersonaFICCT>() == null
                     && !g.collider.transform.IsChildOf(transform))
                paredMasCerca = g.distance;
        }
        distancia = Mathf.Max(0.5f, paredMasCerca);

        Vector3 fin = c.position + c.forward * distancia;
        linea.SetPosition(0, inicio);
        linea.SetPosition(1, fin);
        float pulso = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
        Color cl = color * pulso; cl.a = 1f;
        linea.startColor = linea.endColor = cl;
        linea.sharedMaterial.SetColor("_BaseColor", cl);
        linea.sharedMaterial.color = cl;

        // Aro mirando al jugador al final del alcance (muestra el límite).
        float radio = 0.22f;
        for (int i = 0; i < puntosAro; i++)
        {
            float ang = i * Mathf.PI * 2f / puntosAro;
            aro.SetPosition(i, fin + (c.right * Mathf.Cos(ang) + c.up * Mathf.Sin(ang)) * radio);
        }
        aro.startColor = aro.endColor = cl;
    }

    void OnDisable()
    {
        FocoFuego.AlApagarse -= FuegoApagado;
        MostrarGuia(false);
        if (chorro != null) chorro.Stop();
    }

    void Update()
    {
        ActualizarGuia();
        bool usando = tieneExtintor && carga > 0f && Mouse.current.leftButton.isPressed;

        if (usando && !chorro.isEmitting) chorro.Play();
        if (!usando && chorro.isEmitting) chorro.Stop();
        if (!usando) return;

        carga -= Time.deltaTime;
        ActualizarTexto();

        // QueryTriggerInteraction.Collide: los fuegos son triggers.
        Ray rayo = new Ray(camara.transform.position, camara.transform.forward);
        RaycastHit[] golpes = Physics.SphereCastAll(rayo, 0.4f, alcance, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit g in golpes)
        {
            FocoFuego fuego = g.collider.GetComponentInParent<FocoFuego>();
            if (fuego != null) fuego.RecibirExtintor(Time.deltaTime);
        }

        if (carga <= 0f)
        {
            GestorSimulacion.Instancia.Avisar("El extintor se vació.", 2.5f);
            if (modeloEnMano != null) modeloEnMano.SetActive(false);
            tieneExtintor = false;
            Equipado = false;
            MostrarGuia(false);
        }
    }

    void ActualizarTexto()
    {
        if (textoCarga == null) return;
        textoCarga.enabled = tieneExtintor;
        textoCarga.text = $"Extintor: {Mathf.CeilToInt(carga / cargaSegundos * 100f)}%";
    }
}
