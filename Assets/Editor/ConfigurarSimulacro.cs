using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.UI;

// Arma el simulacro sobre el edificio generado: HUD, gestor, alarma, fuego que se propaga,
// humo, extintores, personas con NavMesh, señales, luces, puertas de emergencia y derrumbe.
// Menú: FICCT > Configurar simulacro. Borra y vuelve a crear "Simulacro" y "HUD_FICCT".
public static class ConfigurarSimulacro
{
    const float AltoPiso = 3.5f;
    static int capaEscenario, capaInteractuable;
    static Transform zonas;
    static TMP_FontAsset fuente;

    [MenuItem("FICCT/Configurar simulacro")]
    public static void Configurar()
    {
        capaEscenario = LayerMask.NameToLayer("Escenario");
        capaInteractuable = LayerMask.NameToLayer("Interactuable");
        zonas = GameObject.Find("FICCT/Zonas").transform;
        fuente = TMP_Settings.defaultFontAsset;

        DesactivarViejo();

        GameObject viejo = GameObject.Find("Simulacro");
        if (viejo != null) Object.DestroyImmediate(viejo);
        Transform raiz = new GameObject("Simulacro").transform;

        GameObject jugador = GameObject.Find("Jugador");
        jugador.tag = "Player";
        Camera camara = jugador.GetComponentInChildren<Camera>();

        // ---------- HUD
        Hud hud = CrearHud();

        // ---------- Jugador
        InteractorJugador interactor = Componente<InteractorJugador>(jugador);
        Asignar(interactor, "camara", camara);
        Asignar(interactor, "indicacion", hud.indicacion);
        AsignarMascara(interactor, "capas", (1 << capaEscenario) | (1 << capaInteractuable));

        LanzadorExtintor lanzador = Componente<LanzadorExtintor>(jugador);
        Asignar(lanzador, "camara", camara);
        Asignar(lanzador, "chorro", CrearChorro(camara.transform));
        Asignar(lanzador, "modeloEnMano", CrearExtintorEnMano(camara.transform));
        Asignar(lanzador, "textoCarga", hud.carga);

        jugador.transform.position = new Vector3(0f, 4 * AltoPiso, 2f);
        jugador.transform.rotation = Quaternion.identity;

        // ---------- Navegación: piso actual, aviso de personas cercanas y mapa
        CrearNavegacion(jugador, camara, hud);

        // ---------- Gestor
        GameObject goGestor = new GameObject("Gestor");
        goGestor.transform.SetParent(raiz);
        GestorSimulacion gestor = goGestor.AddComponent<GestorSimulacion>();
        Asignar(gestor, "controlador", jugador.GetComponent<ControladorPrimeraPersona>());
        Asignar(gestor, "interactor", interactor);
        Asignar(gestor, "lanzador", lanzador);
        Asignar(gestor, "textoMisiones", hud.misiones);
        Asignar(gestor, "fondoMisiones", hud.fondoMisiones);
        Asignar(gestor, "textoReloj", hud.reloj);
        Asignar(gestor, "textoAviso", hud.aviso);
        Asignar(gestor, "panel", hud.panel);
        Asignar(gestor, "tituloPanel", hud.titulo);
        Asignar(gestor, "detallePanel", hud.detalle);

        AudioSource alarma = goGestor.AddComponent<AudioSource>();
        alarma.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        alarma.loop = true;
        alarma.playOnAwake = false;
        alarma.volume = 0.3f;

        GestorIncendio incendio = goGestor.AddComponent<GestorIncendio>();
        RutaBloqueada ruta = goGestor.AddComponent<RutaBloqueada>();
        ControlIluminacion iluminacion = goGestor.AddComponent<ControlIluminacion>();

        // ---------- Escenario del simulacro
        Transform indicadores = Grupo("Indicadores", raiz);
        Material amarillo = MatBrillo("FlechaExtintor", new Color(1f, 0.85f, 0.1f));
        Material rojo = MatBrillo("FlechaAlarma", new Color(1f, 0.15f, 0.1f));
        Material naranja = MatBrillo("FlechaPersona", new Color(0.1f, 1f, 0.95f));   // celeste: contrasta con el fuego y la luz roja
        GameObject pulsador = CrearPulsador(raiz, new Vector3(-1.38f, 4 * AltoPiso + 1.35f, 8.6f));
        Flecha(indicadores, pulsador.transform, IndicadorFlotante.Condicion.AntesDeLaAlarma, 0.7f, rojo);
        foreach (Vector3 pos in new[] { new Vector3(1.3f, 4 * AltoPiso + 0.9f, 8.6f), new Vector3(1.3f, 3 * AltoPiso + 0.9f, 26f),
                                        new Vector3(1.3f, 2 * AltoPiso + 0.9f, 8.6f), new Vector3(1.3f, 1 * AltoPiso + 0.9f, 16f) })
        {
            GameObject ext = CrearExtintor(raiz, pos);
            Flecha(indicadores, ext.transform, IndicadorFlotante.Condicion.MientrasExista, 1.15f, amarillo);
        }
        CrearZonaSegura(raiz);
        CrearIncendio(raiz, incendio);
        ruta.Configurar(CrearDerrumbe(raiz));
        Asignar(ruta, "sonido", null);
        List<Puerta> puertas = CrearPuertasEmergencia(raiz);
        List<SenalSalida> senales = CrearSenales(raiz);
        CrearCartelesAscensor(raiz);
        CrearIluminacion(raiz, iluminacion);
        Asignar(iluminacion, "destelloPantalla", hud.destello);
        CrearPuertasInteriores(raiz);
        Transform inhaladores = Grupo("Inhaladores", raiz);
        Material verde = MatBrillo("FlechaInhalador", new Color(0.2f, 1f, 0.3f));
        foreach (Vector3 pos in new[] { new Vector3(-1.4f, 4 * AltoPiso + 1.25f, 15.5f), new Vector3(-1.4f, 3 * AltoPiso + 1.25f, 1.5f),
                                        new Vector3(-1.4f, 2 * AltoPiso + 1.25f, 22f), new Vector3(-1.4f, 1 * AltoPiso + 1.25f, 8.5f) })
        {
            GameObject modeloInh = CrearInhalador(inhaladores, pos);
            Flecha(indicadores, modeloInh.transform, IndicadorFlotante.Condicion.MientrasExista, 0.65f, verde);
        }
        CrearSaltoBalcon(raiz);
        CrearTextoVida(jugador);
        List<PersonaFICCT> personas = CrearPersonas(raiz);
        foreach (PersonaFICCT p in personas)
            if (p.gameObject.layer == capaInteractuable)   // heridas y desorientada
                Flecha(indicadores, p.transform, IndicadorFlotante.Condicion.PersonaNecesitaAyuda, 2.1f, naranja, 1.7f);

        // ---------- Eventos
        UnityEventTools.AddPersistentListener(gestor.alIniciarIncendio, incendio.Iniciar);
        UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, iluminacion.ActivarEmergencia);
        UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, alarma.Play);
        HumoAmbiente ambiente = Object.FindAnyObjectByType<HumoAmbiente>();
        if (ambiente != null) UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, ambiente.Activar);
        foreach (Puerta p in puertas) UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, p.Abrir);
        foreach (SenalSalida s in senales) UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, s.MostrarEmergencia);
        foreach (PersonaFICCT p in personas) UnityEventTools.AddPersistentListener(gestor.alIniciarEmergencia, p.Evacuar);
        UnityEventTools.AddPersistentListener(gestor.alBloquearRuta, ruta.Bloquear);

        EditorSceneManager.MarkSceneDirty(jugador.scene);
        Debug.Log($"Simulacro configurado: {personas.Count} personas, {senales.Count} señales, {puertas.Count} puertas de emergencia.");
    }

    // ================================================================ Partes

    static void DesactivarViejo()
    {
        foreach (string nombre in new[] { "Emergencia/GestorEmergencia", "Emergencia/Fuego_1", "Emergencia/Fuego_2", "Emergencia/LucesAlarma" })
        {
            GameObject g = GameObject.Find(nombre);
            if (g != null) g.SetActive(false);
        }
    }

    class Hud
    {
        public IndicacionHUD indicacion;
        public TMP_Text misiones, reloj, aviso, carga, titulo, detalle;
        public GameObject panel;
        public RectTransform fondoMisiones;
        public Image destello;
    }

    static Hud CrearHud()
    {
        Canvas canvas = GameObject.Find("HUD").GetComponent<Canvas>();
        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        if (escalador != null)
        {
            escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escalador.referenceResolution = new Vector2(1920, 1080);
            escalador.matchWidthOrHeight = 0.5f;
        }
        Transform viejo = canvas.transform.Find("HUD_FICCT");
        if (viejo != null) Object.DestroyImmediate(viejo.gameObject);

        RectTransform raiz = NuevoRect("HUD_FICCT", canvas.transform);
        Estirar(raiz);
        Hud hud = new Hud();

        // Velo rojo de la alarma (va primero: queda debajo de todo el HUD).
        RectTransform destello = NuevoRect("DestelloAlarma", raiz);
        Estirar(destello);
        hud.destello = destello.gameObject.AddComponent<Image>();
        hud.destello.color = new Color(1f, 0f, 0f, 0f);
        hud.destello.raycastTarget = false;

        // Cuadro negro transparente detrás de la lista de misiones (Tab lo pliega).
        RectTransform fondo = NuevoRect("FondoMisiones", raiz);
        fondo.anchorMin = fondo.anchorMax = fondo.pivot = new Vector2(0, 1);
        fondo.anchoredPosition = new Vector2(18, -68);
        fondo.sizeDelta = new Vector2(720, 250);
        Image imgFondo = fondo.gameObject.AddComponent<Image>();
        imgFondo.color = new Color(0f, 0f, 0f, 0.55f);
        imgFondo.raycastTarget = false;
        hud.fondoMisiones = fondo;
        hud.misiones = Texto("Misiones", raiz, new Vector2(0, 1), new Vector2(30, -75), new Vector2(700, 260), 26, TextAlignmentOptions.TopLeft);
        hud.reloj = Texto("Reloj", raiz, new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(400, 60), 40, TextAlignmentOptions.Top);
        hud.aviso = Texto("Aviso", raiz, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1300, 140), 34, TextAlignmentOptions.Top);
        hud.aviso.color = new Color(1f, 0.85f, 0.3f);
        hud.aviso.enabled = false;
        TMP_Text textoIndicacion = Texto("Indicacion", raiz, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(1000, 60), 34, TextAlignmentOptions.Bottom);
        hud.carga = Texto("CargaExtintor", raiz, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(400, 50), 28, TextAlignmentOptions.BottomRight);

        RectTransform mira = NuevoRect("Mira", raiz);
        mira.anchorMin = mira.anchorMax = new Vector2(0.5f, 0.5f);
        mira.sizeDelta = new Vector2(8, 8);
        mira.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.8f);

        IndicacionHUD indicacion = raiz.gameObject.AddComponent<IndicacionHUD>();
        Asignar(indicacion, "texto", textoIndicacion);
        hud.indicacion = indicacion;

        // Panel de inicio y resultados: va al final para dibujarse encima de todo.
        RectTransform panel = NuevoRect("Panel", raiz);
        Estirar(panel);
        panel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.82f);
        hud.titulo = Texto("Titulo", panel, new Vector2(0.5f, 0.5f), new Vector2(0, 300), new Vector2(1600, 100), 64, TextAlignmentOptions.Center);
        hud.titulo.fontStyle = FontStyles.Bold;
        hud.detalle = Texto("Detalle", panel, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1500, 620), 30, TextAlignmentOptions.Top);
        hud.panel = panel.gameObject;
        return hud;
    }

    static void CrearNavegacion(GameObject jugador, Camera camara, Hud hud)
    {
        int capaMapa = CapaMapa();
        Transform raizHud = hud.indicacion.transform;

        TMP_Text piso = Texto("Piso", raizHud, new Vector2(1, 1), new Vector2(-30, -20), new Vector2(330, 50), 34, TextAlignmentOptions.TopRight);
        piso.fontStyle = FontStyles.Bold;
        piso.color = new Color(1f, 0.9f, 0.4f);
        TMP_Text cercania = Texto("Cercania", raizHud, new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(1200, 60), 32, TextAlignmentOptions.Bottom);
        cercania.color = new Color(1f, 0.6f, 0.2f);

        // Cámara cenital para el mapa: ortográfica, sobre el edificio, ve solo el piso del jugador.
        GameObject goCam = GameObject.Find("CamaraMapa");
        if (goCam != null) Object.DestroyImmediate(goCam);
        goCam = new GameObject("CamaraMapa");
        goCam.transform.SetPositionAndRotation(new Vector3(4f, 10.1f, 14f), Quaternion.Euler(90f, 0f, 0f));
        Camera camMapa = goCam.AddComponent<Camera>();
        camMapa.orthographic = true;
        camMapa.orthographicSize = 28f;
        camMapa.nearClipPlane = 0.05f;
        camMapa.farClipPlane = 3.4f;
        camMapa.clearFlags = CameraClearFlags.SolidColor;
        camMapa.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        camMapa.cullingMask = 1 << capaMapa;             // solo el plano esquemático (líneas guía)
        const string rutaRT = "Assets/Materiales/RT_Mapa.renderTexture";
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rutaRT);
        if (rt == null)
        {
            rt = new RenderTexture(512, 512, 16);
            AssetDatabase.CreateAsset(rt, rutaRT);
        }
        camMapa.targetTexture = rt;
        camara.cullingMask &= ~(1 << capaMapa);         // la cámara del jugador no ve las marcas del mapa

        // Marco del mapa (arriba a la derecha, debajo del piso).
        RectTransform marco = NuevoRect("Mapa", raizHud);
        marco.anchorMin = marco.anchorMax = marco.pivot = new Vector2(1, 1);
        marco.anchoredPosition = new Vector2(-30, -80);
        marco.sizeDelta = new Vector2(330, 330);
        marco.gameObject.AddComponent<Image>().color = new Color(0.25f, 0.8f, 1f, 0.9f);
        RectTransform imagen = NuevoRect("Imagen", marco);
        Estirar(imagen);
        imagen.offsetMin = new Vector2(4, 4);
        imagen.offsetMax = new Vector2(-4, -4);
        imagen.gameObject.AddComponent<RawImage>().texture = rt;
        TMP_Text titulo = Texto("Titulo", marco, new Vector2(0.5f, 0), new Vector2(0, -34), new Vector2(330, 30), 22, TextAlignmentOptions.Top);
        titulo.text = "MAPA (M para agrandar)";
        // Mantener el panel de inicio/resultados por encima de todo.
        hud.panel.transform.SetAsLastSibling();

        // Marca del jugador (flecha roja) y etiquetas del mapa: solo las ve la cámara del mapa.
        Transform marcaVieja = jugador.transform.Find("MarcaMapa");
        if (marcaVieja != null) Object.DestroyImmediate(marcaVieja.gameObject);
        GameObject marca = new GameObject("MarcaMapa");
        marca.transform.SetParent(jugador.transform, false);
        marca.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        GameObject borde = Primitiva(PrimitiveType.Cylinder, "Borde", marca.transform, MatPlano("MapaBlanco", Color.white), false);
        borde.transform.localScale = new Vector3(2.6f, 0.01f, 2.6f);
        GameObject circulo = Primitiva(PrimitiveType.Cylinder, "Circulo", marca.transform, MatPlano("MapaJugador", new Color(1f, 0.15f, 0.15f)), false);
        circulo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        circulo.transform.localScale = new Vector3(2.1f, 0.01f, 2.1f);
        GameObject punta = Primitiva(PrimitiveType.Cube, "Punta", marca.transform, MatPlano("MapaJugador", new Color(1f, 0.15f, 0.15f)), false);
        punta.transform.localPosition = new Vector3(0f, 0.03f, 1.5f);
        punta.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        punta.transform.localScale = new Vector3(1.3f, 0.01f, 1.3f);
        GameObject puntaBorde = Primitiva(PrimitiveType.Cube, "PuntaBorde", marca.transform, MatPlano("MapaBlanco", Color.white), false);
        puntaBorde.transform.localPosition = new Vector3(0f, 0f, 1.6f);
        puntaBorde.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        puntaBorde.transform.localScale = new Vector3(1.7f, 0.01f, 1.7f);
        foreach (Transform t in marca.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capaMapa;

        CrearEtiquetasMapa(capaMapa);
        CrearPlanoMapa(capaMapa);
        // Las marcas del mapa no se muestran en la vista Scene (solo las ve la cámara del mapa).
        Tools.visibleLayers &= ~(1 << capaMapa);

        NavegacionHUD nav = raizHud.gameObject.AddComponent<NavegacionHUD>();
        Asignar(nav, "jugador", jugador.transform);
        Asignar(nav, "textoPiso", piso);
        Asignar(nav, "textoCercania", cercania);
        Asignar(nav, "camaraMapa", camMapa);
        Asignar(nav, "marcoMapa", marco);
        Asignar(nav, "marcaJugador", marca.transform);
    }

    static void CrearEtiquetasMapa(int capa)
    {
        GameObject viejo = GameObject.Find("EtiquetasMapa");
        if (viejo != null) Object.DestroyImmediate(viejo);
        Transform raiz = new GameObject("EtiquetasMapa").transform;
        Quaternion haciaArriba = Quaternion.Euler(90f, 0f, 0f);
        for (int k = 0; k <= 4; k++)
        {
            float y = k * AltoPiso + 2.6f;
            Etiqueta(raiz, "ASCENSORES", new Vector3(k == 0 ? -3.5f : -5.5f, y, 31f), k == 0 ? 7f : 10.4f, new Color(0.1f, 0.1f, 0.1f), capa);
            Etiqueta(raiz, "ESCALERA", new Vector3(6.2f, y, 31f), 10.4f, Color.white, capa);
            Etiqueta(raiz, "SALIDA DE\nEMERGENCIA", new Vector3(0f, y, -10f), 8.8f, Color.white, capa);
            if (k == 0)
            {
                Etiqueta(raiz, "ENTRADA", new Vector3(0f, y, 42.5f), 10.4f, Color.white, capa);
                Etiqueta(raiz, "BIBLIOTECA", new Vector3(3.5f, y, 8f), 10.4f, Color.white, capa);
                Etiqueta(raiz, "PUNTO DE\nENCUENTRO", new Vector3(21f, y - 2.2f, 15f), 13.0f, new Color(0.3f, 1f, 0.4f), capa);
                Etiqueta(raiz, "PLAZA >", new Vector3(13f, y - 2.2f, -4.5f), 10.4f, Color.white, capa);
            }
            else
            {
                Etiqueta(raiz, "BAÑOS", new Vector3(-5.5f, y, -3f), 8.8f, Color.white, capa);
                Etiqueta(raiz, "BAÑOS", new Vector3(5.5f, y, -3f), 8.8f, Color.white, capa);
                Etiqueta(raiz, "AULAS", new Vector3(-5.5f, y, 14f), 10.4f, new Color(0.7f, 0.85f, 1f), capa);
                Etiqueta(raiz, "AULAS", new Vector3(5.5f, y, 14f), 10.4f, new Color(0.7f, 0.85f, 1f), capa);
                string frente = k == 1 ? "BALCÓN" : k == 4 ? "AUDITORIO" : "OFICINAS";
                Etiqueta(raiz, frente, new Vector3(0f, y, 37f), 10.4f, Color.white, capa);
            }
        }
    }

    // Dibuja el plano del mapa: cada pared del edificio se vuelve una línea clara, los ascensores un bloque
    // amarillo, la escalera un recuadro verde, y una línea punteada verde marca el camino de evacuación.
    static void CrearPlanoMapa(int capa)
    {
        GameObject viejo = GameObject.Find("PlanoMapa");
        if (viejo != null) Object.DestroyImmediate(viejo);
        Transform raiz = new GameObject("PlanoMapa").transform;
        Material linea = MatPlano("MapaLinea", new Color(0.55f, 0.85f, 1f));
        Material ascensor = MatPlano("MapaAscensor", new Color(1f, 0.8f, 0.15f));
        Material escalera = MatPlano("MapaEscalera", new Color(0.2f, 0.75f, 0.35f));
        Material ruta = MatPlano("MapaRuta", new Color(0.3f, 1f, 0.45f));
        Material piso = MatPlano("MapaPiso", new Color(0.1f, 0.13f, 0.19f));

        Transform ficct = GameObject.Find("FICCT").transform;
        for (int k = 0; k <= 4; k++)
        {
            float y = k * AltoPiso + 2.4f;
            Transform nivel = ficct.Find(k == 0 ? "PlantaBaja" : $"Piso_{k}");
            Transform grupo = new GameObject(k == 0 ? "Mapa_PB" : $"Mapa_P{k}").transform;
            grupo.SetParent(raiz);

            Plano(grupo, "Piso", new Vector3(0f, y - 0.05f, 17f), new Vector3(19f, 46f), piso, capa);
            foreach (Renderer r in nivel.Find("Muros").GetComponentsInChildren<Renderer>())
            {
                if (r.name != "Tramo" && r.name != "Antepecho") continue;
                Bounds b = r.bounds;
                Plano(grupo, "Linea", new Vector3(b.center.x, y, b.center.z), new Vector2(b.size.x + 0.15f, b.size.z + 0.15f), linea, capa);
            }
            foreach (Renderer r in nivel.Find("Ascensores").GetComponentsInChildren<Renderer>())
            {
                if (r.name != "Bloque") continue;
                Bounds b = r.bounds;
                Plano(grupo, "Ascensores", new Vector3(b.center.x, y + 0.01f, b.center.z), new Vector2(b.size.x, b.size.z), ascensor, capa);
            }
            Plano(grupo, "Escalera", new Vector3(6.25f, y + 0.01f, 31f), new Vector2(6.3f, 5.8f), escalera, capa);
            Plano(grupo, "TorreEmergencia", new Vector3(0f, y + 0.01f, -9.5f), new Vector2(4f, 7f), escalera, capa);

            // Camino de evacuación: puntos verdes por el pasillo hacia la escalera y hacia la salida de emergencia.
            for (float z = -5f; z <= 30f; z += 1.6f)
                Plano(grupo, "Ruta", new Vector3(0f, y + 0.02f, z), new Vector2(0.45f, 0.8f), ruta, capa);
            if (k == 0)
            {
                for (float z = 34f; z <= 46f; z += 1.6f) Plano(grupo, "Ruta", new Vector3(0f, y + 0.02f, z), new Vector2(0.45f, 0.8f), ruta, capa);
                for (float x = 1.6f; x <= 15f; x += 1.6f) Plano(grupo, "Ruta", new Vector3(x, y + 0.02f, 46f), new Vector2(0.8f, 0.45f), ruta, capa);
                for (float x = -1f; x >= -8f; x -= 1.6f) Plano(grupo, "Ruta", new Vector3(x, y + 0.02f, -4.5f), new Vector2(0.8f, 0.45f), ruta, capa);
                for (float x = 1f; x <= 15f; x += 1.6f) Plano(grupo, "Ruta", new Vector3(x, y + 0.02f, -4.5f), new Vector2(0.8f, 0.45f), ruta, capa);
                Plano(grupo, "Plaza", new Vector3(21f, y - 2.2f, 15f), new Vector2(12f, 14f), escalera, capa);
            }
        }
    }

    static void Plano(Transform padre, string nombre, Vector3 centro, Vector2 tam, Material mat, int capa)
    {
        GameObject g = Primitiva(PrimitiveType.Cube, nombre, padre, mat, false);
        g.transform.position = centro;
        g.transform.localScale = new Vector3(tam.x, 0.02f, tam.y);
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.layer = capa;
    }

    // Material sin iluminación: el mapa se ve igual con las luces de emergencia.
    static Material MatPlano(string nombre, Color color)
    {
        string ruta = $"Assets/Materiales/FICCT/Mat_{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (m.shader != unlit) m.shader = unlit;
        m.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Etiqueta(Transform padre, string texto, Vector3 pos, float letra, Color color, int capa)
    {
        TMP_Text t = Texto3D("Etiqueta_" + texto, padre, pos, Quaternion.Euler(90f, 0f, 0f), texto, letra, color);
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(24f, 8f);
        t.gameObject.layer = capa;
    }

    // Crea (si no existe) la capa "Mapa" para las marcas que solo ve la cámara del mapa.
    static int CapaMapa()
    {
        int capa = LayerMask.NameToLayer("Mapa");
        if (capa >= 0) return capa;
        SerializedObject tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty capas = tm.FindProperty("layers");
        for (int i = 9; i < 32; i++)
        {
            SerializedProperty l = capas.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(l.stringValue))
            {
                l.stringValue = "Mapa";
                tm.ApplyModifiedProperties();
                return i;
            }
        }
        return 0;
    }

    static ParticleSystem CrearChorro(Transform camara)
    {
        Transform viejo = camara.Find("ChorroExtintor");
        if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
        GameObject go = new GameObject("ChorroExtintor");
        go.transform.SetParent(camara, false);
        go.transform.localPosition = new Vector3(0.25f, -0.3f, 0.6f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.startLifetime = 0.6f;
        main.startSpeed = 9f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startColor = new Color(0.95f, 0.95f, 0.95f, 0.6f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emision = ps.emission;
        emision.rateOverTime = 120f;
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 7f;
        forma.radius = 0.05f;
        var tamano = ps.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 1.6f));
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = MaterialHumoParticulas();
        return ps;
    }

    static Material MaterialHumoParticulas()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        ParticleSystemRenderer r = prefab.transform.Find("Humo")?.GetComponent<ParticleSystemRenderer>();
        return r != null ? r.sharedMaterial : null;
    }

    static GameObject CrearExtintorEnMano(Transform camara)
    {
        Transform viejo = camara.Find("ExtintorEnMano");
        if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
        Transform m = ModeloExtintor(camara, "ExtintorEnMano");
        m.localPosition = new Vector3(0.34f, -0.68f, 0.62f);
        m.localRotation = Quaternion.Euler(8f, 200f, 0f);
        m.localScale = Vector3.one * 0.85f;
        foreach (Transform t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        return m.gameObject;
    }

    static GameObject CrearPulsador(Transform raiz, Vector3 pos)
    {
        GameObject p = Primitiva(PrimitiveType.Cube, "PulsadorAlarma", raiz, Mat("Pulsador", "#D41C1C"), true);
        p.transform.position = pos;
        p.transform.localScale = new Vector3(0.06f, 0.16f, 0.16f);
        p.layer = capaInteractuable;
        p.AddComponent<PulsadorAlarma>();
        Texto3D("Cartel", p.transform.parent, pos + new Vector3(0.02f, 0.25f, 0f), Quaternion.Euler(0f, -90f, 0f), "ALARMA\nINCENDIO", 0.7f, Color.red);
        return p;
    }

    // Gabinete de pared con puerta de vidrio y el extintor adentro. Devuelve el extintor (para la flecha).
    static GameObject CrearExtintor(Transform raiz, Vector3 pos)
    {
        Material rojo = Mat("GabineteRojo", "#B01818");
        GameObject g = new GameObject("GabineteExtintor");
        g.transform.SetParent(raiz);
        g.transform.SetPositionAndRotation(new Vector3(1.27f, pos.y + 0.05f, pos.z), Quaternion.Euler(0f, -90f, 0f));   // el frente mira al pasillo
        g.layer = capaInteractuable;

        Parte(PrimitiveType.Cube, "Fondo", g.transform, rojo, new Vector3(0f, 0f, -0.12f), new Vector3(0.5f, 0.8f, 0.02f));
        foreach (float l in new[] { -1f, 1f })
        {
            Parte(PrimitiveType.Cube, "Lateral", g.transform, rojo, new Vector3(l * 0.235f, 0f, 0f), new Vector3(0.03f, 0.8f, 0.26f));
            Parte(PrimitiveType.Cube, "Tapa", g.transform, rojo, new Vector3(0f, l * 0.385f, 0f), new Vector3(0.5f, 0.03f, 0.26f));
            Parte(PrimitiveType.Cube, "MarcoH", g.transform, rojo, new Vector3(0f, l * 0.375f, 0.12f), new Vector3(0.5f, 0.05f, 0.03f));
            Parte(PrimitiveType.Cube, "MarcoV", g.transform, rojo, new Vector3(l * 0.225f, 0f, 0.12f), new Vector3(0.05f, 0.8f, 0.03f));
        }
        GameObject vidrio = Parte(PrimitiveType.Cube, "Vidrio", g.transform,
                                  AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Vidrio.mat"),
                                  new Vector3(0f, 0f, 0.125f), new Vector3(0.42f, 0.7f, 0.01f));
        Parte(PrimitiveType.Cube, "Letrero", g.transform, rojo, new Vector3(0f, 0.5f, -0.05f), new Vector3(0.46f, 0.13f, 0.03f));
        Texto3D("TextoLetrero", g.transform, g.transform.TransformPoint(new Vector3(0f, 0.5f, -0.03f)),
                g.transform.rotation * Quaternion.Euler(0f, 180f, 0f), "EXTINTOR", 0.55f, Color.white);

        Transform extintor = ModeloExtintor(g.transform, "Extintor");
        extintor.localPosition = new Vector3(0f, -0.37f, 0f);
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capaInteractuable;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.gameObject.isStatic = false;

        BoxCollider c = g.AddComponent<BoxCollider>();
        c.size = new Vector3(0.5f, 0.8f, 0.27f);
        Extintor e = g.AddComponent<Extintor>();
        e.Configurar(extintor.gameObject, vidrio);
        return extintor.gameObject;
    }

    // Extintor con detalle: cuerpo rojo, etiqueta, hombro, válvula, manómetro, manija, pasador y manguera.
    // Origen en la base, el frente (manómetro) mira a +Z. Mide ≈ 0,66 m.
    static Transform ModeloExtintor(Transform padre, string nombre)
    {
        Material rojo = Mat("Extintor", "#C81E1E");
        Material negro = Mat("Negro", "#121212");
        Material metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Metal.mat") ?? Mat("Metal", "#9AA0A6");
        Material blanco = Mat("Blanco", "#F2F2F2");
        Material amarillo = Mat("PasadorAmarillo", "#F2C400");

        Transform m = new GameObject(nombre).transform;
        m.SetParent(padre, false);
        Parte(PrimitiveType.Cylinder, "Base", m, negro, new Vector3(0f, 0.015f, 0f), new Vector3(0.176f, 0.015f, 0.176f));
        Parte(PrimitiveType.Cylinder, "Cuerpo", m, rojo, new Vector3(0f, 0.27f, 0f), new Vector3(0.17f, 0.24f, 0.17f));
        Parte(PrimitiveType.Cylinder, "Etiqueta", m, blanco, new Vector3(0f, 0.28f, 0f), new Vector3(0.173f, 0.075f, 0.173f));
        Parte(PrimitiveType.Cylinder, "Franja", m, rojo, new Vector3(0f, 0.28f, 0f), new Vector3(0.175f, 0.012f, 0.175f));
        Parte(PrimitiveType.Sphere, "Hombro", m, rojo, new Vector3(0f, 0.51f, 0f), new Vector3(0.17f, 0.09f, 0.17f));
        Parte(PrimitiveType.Cylinder, "Cuello", m, metal, new Vector3(0f, 0.57f, 0f), new Vector3(0.05f, 0.025f, 0.05f));
        Parte(PrimitiveType.Cube, "Valvula", m, metal, new Vector3(0f, 0.61f, 0f), new Vector3(0.06f, 0.05f, 0.08f));
        GameObject manometro = Parte(PrimitiveType.Cylinder, "Manometro", m, blanco, new Vector3(0f, 0.61f, 0.045f), new Vector3(0.045f, 0.006f, 0.045f));
        manometro.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        GameObject aguja = Parte(PrimitiveType.Cube, "Aguja", m, Mat("Verde", "#1FA84A"), new Vector3(0.008f, 0.615f, 0.049f), new Vector3(0.022f, 0.004f, 0.002f));
        aguja.transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
        GameObject manija = Parte(PrimitiveType.Cube, "Manija", m, negro, new Vector3(0f, 0.655f, -0.03f), new Vector3(0.035f, 0.015f, 0.16f));
        manija.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Parte(PrimitiveType.Cube, "Palanca", m, negro, new Vector3(0f, 0.628f, -0.04f), new Vector3(0.035f, 0.012f, 0.13f));
        Parte(PrimitiveType.Cube, "Pasador", m, amarillo, new Vector3(0.04f, 0.625f, 0f), new Vector3(0.02f, 0.012f, 0.012f));
        GameObject manguera = Parte(PrimitiveType.Capsule, "Manguera", m, negro, new Vector3(0.1f, 0.42f, 0.01f), new Vector3(0.028f, 0.17f, 0.028f));
        manguera.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
        Parte(PrimitiveType.Cylinder, "Union", m, negro, new Vector3(0.05f, 0.6f, 0f), new Vector3(0.025f, 0.05f, 0.025f)).transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
        Parte(PrimitiveType.Cylinder, "Boquilla", m, negro, new Vector3(0.11f, 0.2f, 0.01f), new Vector3(0.04f, 0.05f, 0.04f));
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return m;
    }

    // ---------------------------------------------------------------- Puertas interiores, inhaladores y balcón

    // Aulas y oficinas que empiezan con la puerta cerrada (se abren con E).
    static readonly (int piso, int lado, int aula)[] aulasCerradas =
    {
        (4, 1, 0),   // laboratorio con la persona herida del piso 4
        (3, -1, 1),  // aula con la persona herida del piso 3
        (4, -1, 2), (3, 1, 3), (2, 1, 2), (1, -1, 3),
    };
    static readonly float[] limitesAulas = { 0f, 7f, 14f, 21f, 28f };

    static string NombreAula(int k, int lado, int i) =>
        (k == 4 && lado > 0 && i == 0) ? "P4_Laboratorio" : $"P{k}_Aula_{(lado < 0 ? "Izq" : "Der")}{i + 1}";

    static void CrearPuertasInteriores(Transform raiz)
    {
        Transform grupo = Grupo("PuertasInteriores", raiz);
        foreach (var (k, lado, i) in aulasCerradas)
        {
            float b = limitesAulas[i + 1];
            PuertaInterior(grupo, "Puerta_" + NombreAula(k, lado, i), new Vector3(lado * 1.5f, k * AltoPiso, b - 1.6f), 0.98f, lado * 95f);
        }
        // Oficinas de los pisos 2 y 3: cierran el paso entre la división y el muro del frente.
        for (int k = 2; k <= 3; k++)
            foreach (int lado in new[] { -1, 1 })
                PuertaInterior(grupo, $"Puerta_P{k}_Oficina_{(lado < 0 ? "Izq" : "Der")}", new Vector3(lado * 4f, k * AltoPiso, 38.05f), 1.8f, lado * 95f);
    }

    // Puerta cerrada que gira sobre su bisagra; la hoja corre a lo largo de +Z desde la bisagra.
    static void PuertaInterior(Transform grupo, string nombre, Vector3 bisagraPos, float ancho, float anguloAbierta)
    {
        Material madera = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Madera.mat") ?? Mat("Madera", "#8B5A2B");
        Material metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Metal.mat") ?? Mat("Metal", "#9AA0A6");
        GameObject bisagra = new GameObject(nombre);
        bisagra.transform.SetParent(grupo);
        bisagra.transform.SetPositionAndRotation(bisagraPos, Quaternion.Euler(0f, -90f, 0f));
        bisagra.layer = capaInteractuable;

        GameObject hoja = Parte(PrimitiveType.Cube, "Hoja", bisagra.transform, madera, new Vector3(ancho / 2f, 1.04f, 0f), new Vector3(ancho, 2.08f, 0.05f));
        Object.DestroyImmediate(hoja.GetComponent<Collider>());
        hoja.AddComponent<BoxCollider>();
        hoja.layer = capaInteractuable;
        foreach (float cara in new[] { -1f, 1f })
        {
            GameObject manija = Parte(PrimitiveType.Cube, "Manija", hoja.transform, metal,
                                      new Vector3(0.4f, -0.02f, cara * 1.6f), new Vector3(0.12f, 0.02f, 0.6f));
            manija.layer = capaInteractuable;
        }
        NavMeshObstacle obs = hoja.AddComponent<NavMeshObstacle>();
        obs.carving = true;
        obs.carveOnlyStationary = false;

        Puerta puerta = bisagra.AddComponent<Puerta>();
        SerializedObject so = new SerializedObject(puerta);
        so.FindProperty("anguloAbierta").floatValue = anguloAbierta;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Botiquín de pared (mira a +X, pasillo) con un inhalador sobre la repisa. Devuelve el inhalador.
    static GameObject CrearInhalador(Transform grupo, Vector3 pos)
    {
        GameObject g = new GameObject("Botiquin_Inhalador");
        g.transform.SetParent(grupo);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 90f, 0f));
        Material blanco = Mat("Blanco", "#F2F2F2");
        Material verde = Mat("CruzVerde", "#16A34A");
        Parte(PrimitiveType.Cube, "Caja", g.transform, blanco, new Vector3(0f, 0.08f, 0.06f), new Vector3(0.36f, 0.36f, 0.12f));
        Parte(PrimitiveType.Cube, "CruzH", g.transform, verde, new Vector3(0f, 0.08f, 0.122f), new Vector3(0.2f, 0.06f, 0.006f));
        Parte(PrimitiveType.Cube, "CruzV", g.transform, verde, new Vector3(0f, 0.08f, 0.122f), new Vector3(0.06f, 0.2f, 0.006f));
        Parte(PrimitiveType.Cube, "Repisa", g.transform, blanco, new Vector3(0f, -0.18f, 0.09f), new Vector3(0.32f, 0.02f, 0.18f));
        Texto3D("TextoInhalador", g.transform, g.transform.TransformPoint(new Vector3(0f, 0.32f, 0.02f)),
                g.transform.rotation * Quaternion.Euler(0f, 180f, 0f), "INHALADOR", 0.45f, new Color(0.3f, 1f, 0.4f));

        Transform inh = new GameObject("Inhalador").transform;
        inh.SetParent(g.transform, false);
        inh.localPosition = new Vector3(0f, -0.17f, 0.12f);
        Parte(PrimitiveType.Cube, "Cartucho", inh, Mat("InhaladorAzul", "#2563EB"), new Vector3(0f, 0.07f, 0f), new Vector3(0.05f, 0.12f, 0.035f));
        Parte(PrimitiveType.Cube, "Boquilla", inh, blanco, new Vector3(0f, 0.015f, 0.03f), new Vector3(0.05f, 0.03f, 0.06f));
        Parte(PrimitiveType.Cylinder, "Tapa", inh, Mat("InhaladorTapa", "#F97316"), new Vector3(0f, 0.135f, 0f), new Vector3(0.03f, 0.008f, 0.03f));

        foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capaInteractuable;
        BoxCollider c = g.AddComponent<BoxCollider>();
        c.center = new Vector3(0f, 0f, 0.09f);
        c.size = new Vector3(0.36f, 0.6f, 0.2f);
        Inhalador inhalador = g.AddComponent<Inhalador>();
        inhalador.Configurar(inh.gameObject);
        return inh.gameObject;
    }

    // Zona de interacción delante de la baranda del frente del balcón (piso 1).
    static void CrearSaltoBalcon(Transform raiz)
    {
        GameObject g = new GameObject("SaltoBalcon");
        g.transform.SetParent(raiz);
        g.transform.position = new Vector3(0f, AltoPiso + 0.95f, 39.78f);
        g.layer = capaInteractuable;
        BoxCollider c = g.AddComponent<BoxCollider>();
        c.size = new Vector3(18.6f, 0.9f, 0.2f);
        g.AddComponent<SaltoBalcon>();
    }

    // Porcentaje de vida encima de la barra.
    static void CrearTextoVida(GameObject jugador)
    {
        SaludJugador salud = jugador.GetComponent<SaludJugador>();
        if (salud == null) return;
        Slider barra = new SerializedObject(salud).FindProperty("barraVida").objectReferenceValue as Slider;
        if (barra == null) return;
        Transform viejo = barra.transform.Find("TextoVida");
        if (viejo != null) Object.DestroyImmediate(viejo.gameObject);
        TMP_Text t = Texto("TextoVida", barra.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 40), 24, TextAlignmentOptions.Center);
        t.fontStyle = FontStyles.Bold;
        t.text = "100%";
        Asignar(salud, "textoVida", t);
    }

    // Flecha brillante que apunta hacia abajo (asta + punta en V), flota y gira sobre el objetivo.
    static void Flecha(Transform padre, Transform objetivo, IndicadorFlotante.Condicion condicion, float altura, Material mat, float tamano = 1f)
    {
        GameObject raiz = new GameObject("Flecha_" + objetivo.name);
        raiz.transform.SetParent(padre);
        raiz.transform.position = objetivo.position + Vector3.up * altura;
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(raiz.transform, false);
        visual.transform.localScale = Vector3.one * tamano;
        GameObject asta = Primitiva(PrimitiveType.Cube, "Asta", visual.transform, mat, false);
        asta.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        asta.transform.localScale = new Vector3(0.12f, 0.4f, 0.12f);
        foreach (float lado in new[] { -1f, 1f })
        {
            GameObject ala = Primitiva(PrimitiveType.Cube, "Punta", visual.transform, mat, false);
            ala.transform.localPosition = new Vector3(lado * 0.1f, 0.14f, 0f);
            ala.transform.localRotation = Quaternion.Euler(0f, 0f, -lado * 40f);   // forma una V que apunta hacia abajo
            ala.transform.localScale = new Vector3(0.12f, 0.38f, 0.12f);
        }
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        raiz.AddComponent<IndicadorFlotante>().Configurar(objetivo, condicion, altura, visual);
    }

    // Material que brilla (emisión fuerte: con el Bloom se ve con halo).
    // Material sin iluminación (no lo tiñe la luz roja de emergencia) que se dibuja después del humo,
    // así la flecha se ve aunque haya humo delante (las paredes sí la siguen tapando).
    static Material MatBrillo(string nombre, Color color)
    {
        string ruta = $"Assets/Materiales/FICCT/Mat_{nombre}.mat";
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = unlit;
        m.SetColor("_BaseColor", color * 2.2f);   // más de 1: el Bloom le da halo
        m.renderQueue = 3200;                    // después de las partículas de humo (3000)
        EditorUtility.SetDirty(m);
        return m;
    }

    static void CrearZonaSegura(Transform raiz)
    {
        GameObject z = new GameObject("ZonaSegura");
        z.transform.SetParent(raiz);
        z.transform.position = new Vector3(21f, 1.2f, 15f);
        BoxCollider c = z.AddComponent<BoxCollider>();
        c.isTrigger = true;
        c.size = new Vector3(12f, 2.4f, 14f);
        z.AddComponent<ZonaSegura>();
        // Cartel al fondo de la plaza: se lee viniendo desde el edificio (mirando hacia +X).
        Texto3D("Cartel", raiz, new Vector3(27.3f, 2.6f, 15f), Quaternion.Euler(0f, 90f, 0f), "PUNTO DE ENCUENTRO", 2.2f, new Color(0.2f, 0.9f, 0.4f));
    }

    // ---------------------------------------------------------------- Fuego y humo

    static void CrearIncendio(Transform raiz, GestorIncendio gestor)
    {
        Transform grupo = Grupo("Incendio", raiz);
        float p1 = AltoPiso, p2 = 2 * AltoPiso, p3 = 3 * AltoPiso;

        ZonaHumo h1 = CrearHumo(grupo, 1), h2 = CrearHumo(grupo, 2), h3 = CrearHumo(grupo, 3), h4 = CrearHumo(grupo, 4);

        float p4 = 4 * AltoPiso;
        // El incendio empieza en un aula del piso 4 y va bajando piso por piso.
        var etapas = new[]
        {
            Etapa(0f, new[] { Fuego(grupo, "Fuego_Origen_P4_Aula", new Vector3(5.5f, p4, 24.5f), true) }, h4),
            Etapa(12f, new[] { Fuego(grupo, "Fuego_P4_Pasillo", new Vector3(0.6f, p4, 19f), false),
                               Fuego(grupo, "Fuego_P4_Hall", new Vector3(-0.6f, p4, 32.5f), false) }),
            Etapa(18f, new[] { Fuego(grupo, "Fuego_P4_Auditorio", new Vector3(-6f, p4, 37f), true) }, h3),
            Etapa(20f, new[] { Fuego(grupo, "Fuego_P3_Hall", new Vector3(-0.6f, p3, 32.5f), false),
                               Fuego(grupo, "Fuego_P3_Pasillo", new Vector3(-0.5f, p3, 24f), false) }, h2),
            Etapa(25f, new[] { Fuego(grupo, "Fuego_P3_Aula", new Vector3(5.5f, p3, 24.5f), true),
                               Fuego(grupo, "Fuego_P2_Hall", new Vector3(-0.6f, p2, 32.5f), false) }, h1),
        };
        gestor.Configurar(etapas);
    }

    static GestorIncendio.Etapa Etapa(float segundos, FocoFuego[] focos, params ZonaHumo[] humos)
    {
        return new GestorIncendio.Etapa { segundosDespues = segundos, focos = focos, humos = humos };
    }

    static FocoFuego Fuego(Transform padre, string nombre, Vector3 pos, bool grande)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        GameObject f = (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre);
        PrefabUtility.UnpackPrefabInstance(f, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        f.name = nombre;
        f.transform.position = pos;
        Fuego viejo = f.GetComponent<Fuego>();
        if (viejo != null) Object.DestroyImmediate(viejo);
        foreach (Collider c in f.GetComponents<Collider>()) c.isTrigger = true;

        GameObject bloqueo = null;
        if (grande)
        {
            bloqueo = new GameObject("Bloqueo");
            bloqueo.transform.SetParent(f.transform, false);
            NavMeshObstacle obs = bloqueo.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.size = new Vector3(2.4f, 2f, 2.4f);
            obs.center = new Vector3(0f, 1f, 0f);
            obs.carving = true;
        }

        int capaMapaF = LayerMask.NameToLayer("Mapa");
        if (capaMapaF >= 0)
        {
            GameObject marca = Primitiva(PrimitiveType.Cylinder, "MarcaMapa", f.transform, MatPlano("MapaFuego", new Color(1f, 0.25f, 0.05f)), false);
            marca.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            marca.transform.localScale = new Vector3(2f, 0.01f, 2f);
            marca.layer = capaMapaF;
        }
        FocoFuego foco = f.AddComponent<FocoFuego>();
        foco.Configurar(grande, f.GetComponentsInChildren<ParticleSystem>(true).Where(p => p.transform.parent == f.transform).ToArray(),
                        f.GetComponentInChildren<Light>(true), f.GetComponentInChildren<AudioSource>(true), bloqueo);
        return foco;
    }

    static ZonaHumo CrearHumo(Transform padre, int piso)
    {
        float y = piso * AltoPiso;
        GameObject z = new GameObject($"Humo_P{piso}");
        z.transform.SetParent(padre);
        z.transform.position = new Vector3(0f, y + 1.65f, 14f);
        BoxCollider c = z.AddComponent<BoxCollider>();
        c.size = new Vector3(19f, 3.3f, 40f);
        c.isTrigger = true;
        z.layer = 2; // Ignore Raycast: que no tape el rayo de interacción

        GameObject visual = Primitiva(PrimitiveType.Cube, "CapaHumo", z.transform, AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat"), false);
        visual.transform.position = new Vector3(0f, y + 3.2f, 14f);
        visual.transform.localScale = new Vector3(18.8f, 0.2f, 39.8f);
        visual.layer = 2;

        ZonaHumo humo = z.AddComponent<ZonaHumo>();
        humo.Configurar(visual.GetComponent<Renderer>());
        return humo;
    }

    static GameObject[] CrearDerrumbe(Transform raiz)
    {
        Transform grupo = Grupo("Derrumbe_EscaleraPrincipal", raiz);
        Material escombro = Mat("Escombros", "#4A3628");
        var lista = new List<GameObject>();

        // Bloque invisible que frena al jugador y recorta el NavMesh (tramos entre piso 1 y 2).
        GameObject bloqueo = new GameObject("Bloqueo");
        bloqueo.transform.SetParent(grupo);
        bloqueo.transform.position = new Vector3(6.25f, AltoPiso + 1.75f, 31f);
        BoxCollider bc = bloqueo.AddComponent<BoxCollider>();
        bc.size = new Vector3(6.1f, 3.4f, 5.6f);
        NavMeshObstacle obs = bloqueo.AddComponent<NavMeshObstacle>();
        obs.shape = NavMeshObstacleShape.Box;
        obs.size = bc.size;
        obs.carving = true;
        obs.carveOnlyStationary = false;
        bloqueo.layer = capaEscenario;
        lista.Add(bloqueo);

        Random.InitState(7);
        for (int i = 0; i < 9; i++)
        {
            GameObject e = Primitiva(PrimitiveType.Cube, "Escombro", grupo, escombro, false);
            e.transform.position = new Vector3(Random.Range(3.6f, 9.0f), AltoPiso + Random.Range(0.4f, 3f), Random.Range(28.6f, 33.4f));
            e.transform.rotation = Random.rotation;
            e.transform.localScale = new Vector3(Random.Range(0.6f, 1.6f), Random.Range(0.3f, 0.8f), Random.Range(0.6f, 1.6f));
            lista.Add(e);
        }
        return lista.ToArray();
    }

    // ---------------------------------------------------------------- Puertas, señales, luces

    static List<Puerta> CrearPuertasEmergencia(Transform raiz)
    {
        Transform grupo = Grupo("PuertasEmergencia", raiz);
        Material madera = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Madera.mat");
        var puertas = new List<Puerta>();
        for (int k = 0; k <= 4; k++)
        {
            GameObject bisagra = new GameObject($"PuertaEmergencia_{(k == 0 ? "PB" : "P" + k)}");
            bisagra.transform.SetParent(grupo);
            bisagra.transform.position = new Vector3(-0.6f, k * AltoPiso, -6f);
            bisagra.layer = capaInteractuable;

            GameObject hoja = Primitiva(PrimitiveType.Cube, "Hoja", bisagra.transform, madera, true);
            hoja.transform.localPosition = new Vector3(0.6f, 1.04f, 0f);
            hoja.transform.localScale = new Vector3(1.18f, 2.08f, 0.08f);
            hoja.layer = capaInteractuable;
            NavMeshObstacle obs = hoja.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.carveOnlyStationary = false;

            Puerta puerta = bisagra.AddComponent<Puerta>();
            SerializedObject so = new SerializedObject(puerta);
            so.FindProperty("anguloAbierta").floatValue = -95f;   // abre hacia el pasillo y deja libre el rellano
            so.ApplyModifiedPropertiesWithoutUndo();
            puertas.Add(puerta);
        }
        return puertas;
    }

    static List<SenalSalida> CrearSenales(Transform raiz)
    {
        Transform grupo = Grupo("Senales", raiz);
        Shader sg = Shader.Find("Shader Graphs/SG_Senal");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_SenalSG.mat");
        if (mat == null)
        {
            mat = new Material(sg);
            AssetDatabase.CreateAsset(mat, "Assets/Materiales/Mat_SenalSG.mat");
        }
        Material picto = MaterialPictograma();

        var senales = new List<SenalSalida>();
        for (int k = 1; k <= 4; k++)
        {
            float y = k * AltoPiso;
            // Sobre la puerta de emergencia (se lee desde el pasillo, mirando hacia los baños).
            senales.Add(Senal(grupo, $"Senal_Emergencia_P{k}", new Vector3(0f, y + 2.5f, -5.85f), Quaternion.Euler(0, 180, 0), "SALIDA DE EMERGENCIA", false, mat));
            Cuadro(grupo, "Pictograma", new Vector3(1.5f, y + 1.6f, -5.88f), Quaternion.Euler(0, 180, 0), 0.7f, picto);
            // Colgada del techo frente a la escalera principal.
            senales.Add(Senal(grupo, $"Senal_Escalera_P{k}", new Vector3(0f, y + 2.75f, 26.5f), Quaternion.identity, "SALIDA >", true, mat));
            // Señal intermedia en el pasillo que apunta a la escalera de emergencia.
            Cuadro(grupo, "Pictograma", new Vector3(-1.38f, y + 2.0f, 4f), Quaternion.Euler(0, -90, 0), 0.5f, picto);
        }
        senales.Add(Senal(grupo, "Senal_SalidaPrincipal_PB", new Vector3(0f, 2.75f, 39.5f), Quaternion.identity, "SALIDA", false, mat));
        return senales;
    }

    static SenalSalida Senal(Transform padre, string nombre, Vector3 pos, Quaternion rot, string texto, bool seBloquea, Material mat)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(padre);
        g.transform.SetPositionAndRotation(pos, rot);
        GameObject panelGo = Primitiva(PrimitiveType.Cube, "Panel", g.transform, mat, false);
        panelGo.transform.localPosition = Vector3.zero;
        panelGo.transform.localRotation = Quaternion.identity;
        float ancho = 0.6f + texto.Length * 0.17f;
        panelGo.transform.localScale = new Vector3(ancho, 0.45f, 0.06f);
        TMP_Text t = Texto3D("Texto", g.transform, Vector3.zero, Quaternion.identity, texto, 2.3f, Color.white);
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(ancho - 0.15f, 0.42f);
        t.enableAutoSizing = true;      // el texto se achica si no entra en el panel
        t.fontSizeMin = 0.8f;
        t.fontSizeMax = 2.3f;
        t.transform.localPosition = new Vector3(0f, 0f, -0.06f);
        t.transform.localRotation = Quaternion.identity;
        SenalSalida s = g.AddComponent<SenalSalida>();
        s.Configurar(panelGo.GetComponent<Renderer>(), t, texto, seBloquea);
        return s;
    }

    static Material MaterialPictograma()
    {
        const string ruta = "Assets/Materiales/Mat_Pictograma.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m != null) return m;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texturas/Pictograma_Salida.png");
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", tex);
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", tex);
        m.SetColor("_EmissionColor", Color.white * 0.8f);
        AssetDatabase.CreateAsset(m, ruta);
        return m;
    }

    static void Cuadro(Transform padre, string nombre, Vector3 pos, Quaternion rot, float lado, Material m)
    {
        GameObject q = Primitiva(PrimitiveType.Quad, nombre, padre, m, false);
        q.transform.SetPositionAndRotation(pos, rot);
        q.transform.localScale = new Vector3(lado, lado, 1f);
    }

    static void CrearCartelesAscensor(Transform raiz)
    {
        Transform grupo = Grupo("CartelesAscensor", raiz);
        for (int k = 0; k <= 4; k++)
        {
            Texto3D("NoUsar", grupo, new Vector3(-1.36f, k * AltoPiso + 2.55f, 30.7f), Quaternion.Euler(0f, -90f, 0f),
                    "EN CASO DE INCENDIO\nNO USE EL ASCENSOR", 1.1f, new Color(0.95f, 0.85f, 0.2f));
        }
    }

    static void CrearIluminacion(Transform raiz, ControlIluminacion control)
    {
        Transform grupo = Grupo("Iluminacion", raiz);
        var normales = new List<Light>();
        var emergencia = new List<Light>();
        for (int k = 0; k <= 4; k++)
        {
            float y = k * AltoPiso;
            float[] zs = k == 0 ? new[] { 8f, 28f } : new[] { 2f, 12f, 22f, 31f };
            foreach (float z in zs)
                normales.Add(Luz(grupo, $"Luz_P{k}_{z}", new Vector3(0f, y + 3f, z), new Color(1f, 0.97f, 0.9f), 2.5f, 10f));
            emergencia.Add(Luz(grupo, $"LuzEmergencia_P{k}_A", new Vector3(0f, y + 3f, 6f), new Color(1f, 0.1f, 0.05f), 3f, 11f));
            emergencia.Add(Luz(grupo, $"LuzEmergencia_P{k}_B", new Vector3(0f, y + 3f, 28f), new Color(1f, 0.1f, 0.05f), 3f, 11f));
        }
        control.Configurar(normales.ToArray(), emergencia.ToArray(),
                           AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_Fluorescente.mat"),
                           GameObject.Find("Directional Light")?.GetComponent<Light>());
    }

    static Light Luz(Transform padre, string nombre, Vector3 pos, Color color, float intensidad, float alcance)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(padre);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensidad;
        l.range = alcance;
        l.shadows = LightShadows.None;
        return l;
    }

    // ---------------------------------------------------------------- Personas

    static List<PersonaFICCT> CrearPersonas(Transform raiz)
    {
        Transform grupo = Grupo("Personas", raiz);
        Transform encuentro = zonas.Find("PuntoEncuentro");
        Transform salidaTorre = GameObject.Find("FICCT/EscaleraEmergencia/Zonas_Emergencia/SalidaTorre").transform;
        Transform salidaPrincipal = new GameObject("SalidaPrincipal").transform;
        salidaPrincipal.SetParent(grupo);
        salidaPrincipal.position = new Vector3(0f, 0f, 42f);

        Material[] colores =
        {
            Mat("Persona_Azul", "#2F5DA8"), Mat("Persona_Verde", "#2E8B57"), Mat("Persona_Morada", "#6A4C9C"),
            Mat("Persona_Gris", "#5A6470"), Mat("Persona_Celeste", "#3A9AD9"), Mat("Persona_Oliva", "#7A7A2E"),
        };
        Material amarillo = Mat("Persona_Desorientada", "#E8C21A");
        Material herido = Mat("Persona_Atrapada", "#E2611C");

        Random.InitState(2026);
        var personas = new List<PersonaFICCT>();
        int n = 0;
        for (int k = 1; k <= 4; k++)
        {
            Transform[] rutina = PuntosPiso(k);
            int cantidad = 5;
            for (int i = 0; i < cantidad; i++)
            {
                Transform salida = (n % 2 == 0) ? salidaPrincipal : salidaTorre;   // la mitad prefiere cada escalera
                Transform inicio = rutina[Random.Range(0, rutina.Length)];
                personas.Add(Persona(grupo, $"Persona_{++n:00}_P{k}", inicio.position, PersonaFICCT.Tipo.Normal,
                                     rutina, salida, encuentro, colores[n % colores.Length], Random.Range(1.2f, 2.2f)));
            }
        }

        // Una persona que se desorienta (auditorio del piso 4).
        personas.Add(Persona(grupo, "Persona_Desorientada_P4", zonas.Find("P4_Auditorio").position, PersonaFICCT.Tipo.Desorientada,
                             new[] { zonas.Find("P4_Auditorio"), zonas.Find("P4_Hall"), zonas.Find("P4_Pasillo_4") }, null, encuentro, amarillo, 1.3f));

        // Tres personas atrapadas o heridas.
        var atrapadas = new (string, Vector3)[]
        {
            ("P3_Aula", new Vector3(-6f, 3 * AltoPiso, 9f)),
            ("P4_Laboratorio", new Vector3(2.3f, 4 * AltoPiso, 0.9f)),
            ("P2_BanoMujeres", new Vector3(-5.5f, 2 * AltoPiso, -3f)),
        };
        foreach (var (lugar, pos) in atrapadas)
        {
            personas.Add(Persona(grupo, "Persona_Atrapada_" + lugar, pos, PersonaFICCT.Tipo.Atrapada,
                                 new Transform[0], null, encuentro, herido, 1.5f));
        }
        return personas;
    }

    static Transform[] PuntosPiso(int k)
    {
        var lista = new List<Transform>();
        foreach (Transform t in zonas)
        {
            if (!t.name.StartsWith($"P{k}_") || t.name.EndsWith("_Puerta") || t.name.Contains("Salida") || t.name.Contains("Escalera")) continue;
            bool cerrada = false;
            foreach (var (kc, lc, ic) in aulasCerradas) if (t.name == NombreAula(kc, lc, ic)) cerrada = true;
            if (cerrada) continue;
            lista.Add(t);
        }
        return lista.ToArray();
    }

    static PersonaFICCT Persona(Transform padre, string nombre, Vector3 pos, PersonaFICCT.Tipo tipo, Transform[] rutina,
                                Transform salida, Transform encuentro, Material color, float velocidad)
    {
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 3f, NavMesh.AllAreas)) pos = hit.position;

        GameObject p = new GameObject(nombre);
        p.transform.SetParent(padre);
        p.transform.position = pos;
        p.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        p.layer = tipo == PersonaFICCT.Tipo.Normal ? 0 : capaInteractuable;

        // Personas más pequeñas (≈1,4 m) para que no tapen el paso.
        const float escala = 0.78f;
        CapsuleCollider col = p.AddComponent<CapsuleCollider>();
        col.radius = 0.22f;
        col.height = 1.8f * escala;
        col.center = new Vector3(0f, 0.9f * escala, 0f);

        GameObject modelo = new GameObject("Modelo");
        modelo.transform.SetParent(p.transform, false);
        modelo.transform.localScale = Vector3.one * escala;
        CrearFigura(modelo.transform, color, p.layer, tipo == PersonaFICCT.Tipo.Normal);

        NavMeshAgent a = p.AddComponent<NavMeshAgent>();
        a.radius = 0.22f;
        a.height = 1.8f * escala;
        a.speed = velocidad;
        a.acceleration = 8f;
        a.angularSpeed = 400f;
        a.stoppingDistance = 0.3f;
        a.avoidancePriority = Random.Range(30, 70);

        int capaMapa = LayerMask.NameToLayer("Mapa");
        if (capaMapa >= 0)
        {
            bool ayuda = tipo != PersonaFICCT.Tipo.Normal;
            GameObject punto = Primitiva(PrimitiveType.Cylinder, "MarcaMapa", p.transform,
                                         MatPlano(ayuda ? "MapaAyuda" : "MapaPersona", ayuda ? new Color(1f, 0.55f, 0.1f) : new Color(0.4f, 0.6f, 1f)), false);
            punto.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            punto.transform.localScale = ayuda ? new Vector3(1.4f, 0.01f, 1.4f) : new Vector3(0.7f, 0.01f, 0.7f);
            punto.layer = capaMapa;
        }
        PersonaFICCT persona = p.AddComponent<PersonaFICCT>();
        persona.Configurar(tipo, rutina, salida, encuentro, modelo.transform);
        return persona;
    }

    // ================================================================ Ayudas

    static Transform Grupo(string nombre, Transform padre)
    {
        Transform t = new GameObject(nombre).transform;
        t.SetParent(padre);
        return t;
    }

    // Figura sencilla: piernas, torso, brazos, cabeza con pelo y ojos, y mochila.
    // Piernas y brazos cuelgan de un pivote (cadera / hombro) para que PersonaFICCT los balancee al caminar.
    static readonly string[] coloresPelo = { "#1E1410", "#3B2416", "#5A3A22", "#0F0F12" };
    static readonly string[] coloresPantalon = { "#24324F", "#2B2B2E", "#4A3B2A", "#1F3A5A" };

    static void CrearFigura(Transform modelo, Material camisa, int capa, bool mochila)
    {
        Material piel = Mat("Piel", "#C79A72");
        int ip = Random.Range(0, coloresPelo.Length);
        Material pelo = Mat("Pelo" + ip, coloresPelo[ip]);
        int ic = Random.Range(0, coloresPantalon.Length);
        Material pantalon = Mat("Pantalon" + ic, coloresPantalon[ic]);
        Material zapato = Mat("Zapato", "#151515");
        Material ojo = Mat("Ojo", "#101010");

        foreach (float lado in new[] { -1f, 1f })
        {
            string n = lado < 0 ? "I" : "D";
            Transform cadera = new GameObject("PivotePierna" + n).transform;
            cadera.SetParent(modelo, false);
            cadera.localPosition = new Vector3(lado * 0.11f, 0.9f, 0f);
            Parte(PrimitiveType.Capsule, "Pierna", cadera, pantalon, new Vector3(0f, -0.42f, 0f), new Vector3(0.17f, 0.43f, 0.17f));
            Parte(PrimitiveType.Cube, "Zapato", cadera, zapato, new Vector3(0f, -0.86f, 0.05f), new Vector3(0.15f, 0.08f, 0.26f));

            Transform hombro = new GameObject("PivoteBrazo" + n).transform;
            hombro.SetParent(modelo, false);
            hombro.localPosition = new Vector3(lado * 0.27f, 1.47f, 0f);
            hombro.localRotation = Quaternion.Euler(0f, 0f, lado * 6f);
            Parte(PrimitiveType.Capsule, "Brazo", hombro, camisa, new Vector3(0f, -0.28f, 0f), new Vector3(0.12f, 0.3f, 0.12f));
            Parte(PrimitiveType.Sphere, "Mano", hombro, piel, new Vector3(0f, -0.6f, 0f), Vector3.one * 0.11f);
        }

        Parte(PrimitiveType.Capsule, "Torso", modelo, camisa, new Vector3(0f, 1.2f, 0f), new Vector3(0.42f, 0.34f, 0.26f));
        Parte(PrimitiveType.Cylinder, "Cuello", modelo, piel, new Vector3(0f, 1.55f, 0f), new Vector3(0.1f, 0.05f, 0.1f));
        Parte(PrimitiveType.Sphere, "Cabeza", modelo, piel, new Vector3(0f, 1.69f, 0f), new Vector3(0.24f, 0.27f, 0.25f));
        Parte(PrimitiveType.Sphere, "Pelo", modelo, pelo, new Vector3(0f, 1.75f, -0.02f), new Vector3(0.26f, 0.2f, 0.27f));
        foreach (float lado in new[] { -1f, 1f })
            Parte(PrimitiveType.Sphere, "Ojo", modelo, ojo, new Vector3(lado * 0.05f, 1.7f, 0.115f), Vector3.one * 0.035f);
        if (mochila)
            Parte(PrimitiveType.Cube, "Mochila", modelo, Mat("Mochila", "#2F3E46"), new Vector3(0f, 1.22f, -0.18f), new Vector3(0.3f, 0.36f, 0.13f));

        foreach (Transform t in modelo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = capa;
    }

    static GameObject Parte(PrimitiveType tipo, string nombre, Transform padre, Material mat, Vector3 pos, Vector3 escala)
    {
        GameObject g = Primitiva(tipo, nombre, padre, mat, false);
        g.transform.localPosition = pos;
        g.transform.localScale = escala;
        return g;
    }

    static GameObject Primitiva(PrimitiveType tipo, string nombre, Transform padre, Material mat, bool colision)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
        if (!colision) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    static Material Mat(string nombre, string hex)
    {
        string ruta = $"Assets/Materiales/FICCT/Mat_{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString(hex, out Color c);
            m.SetColor("_BaseColor", c);
            AssetDatabase.CreateAsset(m, ruta);
        }
        return m;
    }

    static RectTransform NuevoRect(string nombre, Transform padre)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform));
        g.transform.SetParent(padre, false);
        g.layer = 5;
        return (RectTransform)g.transform;
    }

    static void Estirar(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static TMP_Text Texto(string nombre, Transform padre, Vector2 ancla, Vector2 pos, Vector2 tamano, float letra, TextAlignmentOptions alineacion)
    {
        RectTransform r = NuevoRect(nombre, padre);
        r.anchorMin = r.anchorMax = r.pivot = ancla;
        r.anchoredPosition = pos;
        r.sizeDelta = tamano;
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (fuente != null) t.font = fuente;
        t.fontSize = letra;
        t.alignment = alineacion;
        t.color = Color.white;
        t.text = "";
        return t;
    }

    static TMP_Text Texto3D(string nombre, Transform padre, Vector3 pos, Quaternion rot, string texto, float letra, Color color)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(padre, false);
        g.transform.SetPositionAndRotation(pos, rot);
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        if (fuente != null) t.font = fuente;
        t.text = texto;
        t.fontSize = letra;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        return t;
    }

    static T Componente<T>(GameObject g) where T : Component
    {
        T c = g.GetComponent<T>();
        return c != null ? c : g.AddComponent<T>();
    }

    static void Asignar(Object destino, string campo, Object valor)
    {
        SerializedObject so = new SerializedObject(destino);
        SerializedProperty p = so.FindProperty(campo);
        if (p == null) { Debug.LogWarning($"Campo {campo} no existe en {destino.GetType().Name}"); return; }
        p.objectReferenceValue = valor;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AsignarMascara(Object destino, string campo, int mascara)
    {
        SerializedObject so = new SerializedObject(destino);
        so.FindProperty(campo).intValue = mascara;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
