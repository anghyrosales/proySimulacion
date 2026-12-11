using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Genera el edificio de la FICCT: planta baja + 4 pisos, aulas, baños, laboratorio,
// escalera interior en U, escalera de emergencia exterior y patio (punto de encuentro).
// Menú: FICCT > Generar edificio. Borra y vuelve a crear el objeto "FICCT".
//
// Ejes: el pasillo va a lo largo de Z. Hacia +Z están oficinas, ascensores (izquierda, -X)
// y escaleras (derecha, +X). Hacia -Z están los baños y la salida de emergencia.
public static class GeneradorFICCT
{
    // Medidas (metros)
    const float AltoPiso = 3.5f;
    const float Losa = 0.2f;
    const float Muro = 0.2f;
    const float AltoMuro = AltoPiso - Losa;
    const float AltoPuerta = 2.1f;
    const int Niveles = 5;               // planta baja (0) + pisos 1 a 4

    const float X0 = -9.5f, X1 = 9.5f;   // ancho del edificio
    const float Z0 = -6f, Z1 = 40f;      // largo del edificio
    const float MedioPasillo = 1.5f;     // pasillo de 3 m
    static readonly float[] LimitesAulas = { 0f, 7f, 14f, 21f, 28f }; // 4 aulas de 7 m por lado

    static Dictionary<string, Material> materiales;
    static int capaEscenario;

    [MenuItem("FICCT/Generar edificio")]
    public static void Generar()
    {
        CrearMateriales();
        capaEscenario = LayerMask.NameToLayer("Escenario");

        GameObject viejo = GameObject.Find("FICCT");
        if (viejo != null)
        {
            Undo.DestroyObjectImmediate(viejo);
        }

        GameObject raiz = new GameObject("FICCT");
        Undo.RegisterCreatedObjectUndo(raiz, "Generar FICCT");
        Transform zonas = Grupo("Zonas", raiz.transform);

        for (int k = 0; k < Niveles; k++)
        {
            ConstruirNivel(k, raiz.transform, zonas);
        }

        // Techo
        Transform techo = Grupo("Techo", raiz.transform);
        float yTecho = Niveles * AltoPiso;
        Caja("Losa_Techo", techo, new Vector3(X0 - 0.1f, yTecho - Losa, Z0), new Vector3(X1 + 0.1f, yTecho, Z1 + 0.1f), "Concreto");

        ConstruirEscaleraInterior(raiz.transform);
        ConstruirEscaleraEmergencia(raiz.transform);
        ConstruirExterior(raiz.transform, zonas);

        // NavMesh solo con los colisionadores del edificio.
        NavMeshSurface superficie = raiz.AddComponent<NavMeshSurface>();
        superficie.collectObjects = CollectObjects.Children;
        superficie.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        superficie.BuildNavMesh();

        Debug.Log("FICCT generada: 5 niveles, NavMesh horneado.");
    }

    // ---------------------------------------------------------------- Niveles

    static void ConstruirNivel(int k, Transform raiz, Transform zonas)
    {
        float y = k * AltoPiso;
        Transform nivel = Grupo(k == 0 ? "PlantaBaja" : $"Piso_{k}", raiz);
        nivel.position = Vector3.zero;

        // Losa del piso. En los pisos altos queda el hueco de la escalera interior.
        if (k == 0)
        {
            Caja("Losa", nivel, new Vector3(X0, y - Losa, Z0), new Vector3(X1, y, Z1), "Ceramica");
        }
        else
        {
            Caja("Losa", nivel, new Vector3(X0, y - Losa, Z0), new Vector3(X1, y, 34.5f), "Ceramica");
            Caja("Losa_Frente", nivel, new Vector3(X0, y - Losa, 34.5f), new Vector3(5.5f, y, Z1), "Ceramica");
        }

        // Muros exteriores
        Transform muros = Grupo("Muros", nivel);
        MuroZ("Muro_Oeste", muros, X0, Z0, Z1, y, AltoMuro, "Pared");
        MuroZ("Muro_Este", muros, X1, Z0, Z1, y, AltoMuro, "Pared");
        if (k == 0)
        {
            // Salida principal, junto a la escalera.
            MuroX("Muro_Frente", muros, Z1, X0, X1, y, AltoMuro, "Pared", new Hueco(3.4f, 5.2f, AltoPuerta));
        }
        else
        {
            MuroX("Muro_Frente", muros, Z1, X0, X1, y, AltoMuro, "Pared");
        }
        // Fondo: puerta hacia la escalera de emergencia (donde está la ventana).
        MuroX("Muro_Fondo", muros, Z0, X0, X1, y, AltoMuro, "Pared", new Hueco(-0.6f, 0.6f, AltoPuerta));

        // Ascensores (izquierda) y caja de escalera (derecha) en todos los niveles.
        MuroX("Muro_Ascensores", muros, 34f, X0, -5.5f, y, AltoMuro, "ParedGris");
        MuroZ("Muro_Ascensores_Lado", muros, -5.5f, 34f, Z1, y, AltoMuro, "ParedGris");
        PuertasAscensor(nivel, y);
        MuroZ("Muro_Escalera", muros, 5.5f, 34f, Z1, y, AltoMuro, "Pared");

        Marcador(zonas, k == 0 ? "PB_Hall" : $"P{k}_Hall", new Vector3(0f, y, 31f));
        Marcador(zonas, k == 0 ? "PB_Escalera" : $"P{k}_Escalera", new Vector3(8.5f, y, 34.2f));
        Marcador(zonas, k == 0 ? "PB_SalidaEmergencia" : $"P{k}_SalidaEmergencia", new Vector3(0f, y, -5.2f));

        if (k == 0)
        {
            // Planta baja: por ahora solo el cascarón con las dos salidas.
            Marcador(zonas, "PB_Centro", new Vector3(0f, y, 15f));
            return;
        }

        // Oficinas (piso 4: auditorio)
        bool esAuditorio = k == 4;
        MuroX(esAuditorio ? "Muro_Auditorio" : "Muro_Oficinas", muros, 34f, -5.5f, 5.5f, y, AltoMuro, "Pared",
              new Hueco(esAuditorio ? -1f : -0.6f, esAuditorio ? 1f : 0.6f, AltoPuerta));
        Marcador(zonas, esAuditorio ? $"P{k}_Auditorio" : $"P{k}_Oficinas", new Vector3(0f, y, 37f));

        // Aulas a ambos lados del pasillo
        for (int lado = -1; lado <= 1; lado += 2)
        {
            string sufijo = lado < 0 ? "Izq" : "Der";
            float xPasillo = lado * MedioPasillo;
            float xFondo = lado * 9.5f;
            float xCentro = lado * 5.5f;

            for (int i = 0; i < 4; i++)
            {
                float a = LimitesAulas[i];
                float b = LimitesAulas[i + 1];
                bool espacioEspecial = lado > 0 && i == 0; // junto al baño de hombres

                if (espacioEspecial && (k == 1 || k == 2))
                {
                    // Zona abierta con mesas (sin muro hacia el pasillo).
                    Marcador(zonas, $"P{k}_Mesas", new Vector3(xCentro, y, (a + b) / 2f));
                    continue;
                }

                MuroZ($"Muro_Aula_{sufijo}{i + 1}", muros, xPasillo, a, b, y, AltoMuro, "Pared",
                      new Hueco(b - 1.6f, b - 0.6f, AltoPuerta));

                string nombre = espacioEspecial && k == 4 ? $"P{k}_Laboratorio" : $"P{k}_Aula_{sufijo}{i + 1}";
                Marcador(zonas, nombre, new Vector3(xCentro, y, (a + b) / 2f));
                Marcador(zonas, nombre + "_Puerta", new Vector3(lado * 0.8f, y, b - 1.1f));
            }

            // Divisiones entre aulas
            foreach (float z in LimitesAulas)
            {
                MuroX($"Division_{sufijo}_{z}", muros, z, Mathf.Min(xPasillo, xFondo), Mathf.Max(xPasillo, xFondo), y, AltoMuro, "Pared");
            }

            // Baños: mujeres a la izquierda (-X), hombres a la derecha (+X) mirando hacia el frente.
            string bano = lado < 0 ? "BanoMujeres" : "BanoHombres";
            MuroZ($"Muro_{bano}", muros, xPasillo, Z0, 0f, y, AltoMuro, "Pared", new Hueco(-2.2f, -1.2f, AltoPuerta));
            Marcador(zonas, $"P{k}_{bano}", new Vector3(xCentro, y, -3f));
        }

        // Pasillo: puntos de recorrido para las personas
        for (int p = 0; p <= 4; p++)
        {
            Marcador(zonas, $"P{k}_Pasillo_{p}", new Vector3(0f, y, -3f + p * 7.5f));
        }

        if (k == 4)
        {
            Laboratorio(nivel, y);
        }

        LucesTecho(nivel, y);
    }

    static void PuertasAscensor(Transform nivel, float y)
    {
        Transform asc = Grupo("Ascensores", nivel);
        foreach (float x in new[] { -8.4f, -6.6f })
        {
            Caja("PuertaAscensor", asc, new Vector3(x - 0.55f, y, 33.86f), new Vector3(x + 0.55f, y + 2.2f, 33.9f), "Ascensor", false);
        }
    }

    static void Laboratorio(Transform nivel, float y)
    {
        Transform lab = Grupo("Laboratorio", nivel);
        for (int fila = 0; fila < 3; fila++)
        {
            float z = 1.6f + fila * 2.1f;
            Caja($"Mesa_{fila}", lab, new Vector3(3.2f, y, z - 0.35f), new Vector3(8.8f, y + 0.75f, z + 0.35f), "Madera");
            for (int c = 0; c < 4; c++)
            {
                float x = 3.9f + c * 1.4f;
                Caja("Monitor", lab, new Vector3(x - 0.28f, y + 0.8f, z + 0.12f), new Vector3(x + 0.28f, y + 1.15f, z + 0.17f), "Monitor", false);
            }
        }
    }

    static void LucesTecho(Transform nivel, float y)
    {
        Transform luces = Grupo("Fluorescentes", nivel);
        for (float z = -4f; z <= 32f; z += 4f)
        {
            Caja("Tubo", luces, new Vector3(-0.05f, y + AltoMuro - 0.06f, z - 0.6f), new Vector3(0.05f, y + AltoMuro, z + 0.6f), "Fluorescente", false);
        }
    }

    // ---------------------------------------------------------------- Escaleras

    // Escalera en U dentro de la caja derecha (x 5.5..9.5, z 34..40).
    static void ConstruirEscaleraInterior(Transform raiz)
    {
        Transform esc = Grupo("EscaleraInterior", raiz);
        Caja("Divisor", esc, new Vector3(7.4f, 0f, 34.5f), new Vector3(7.6f, Niveles * AltoPiso - Losa, 38.5f), "Pared");

        for (int k = 0; k < Niveles - 1; k++)
        {
            float y = k * AltoPiso;
            Tramo($"Tramo_{k}_A", esc, 7.6f, 9.4f, 34.5f, 38.5f, y, y + AltoPiso / 2f);
            Caja($"Descanso_{k}", esc, new Vector3(5.6f, y + AltoPiso / 2f - Losa, 38.5f), new Vector3(9.4f, y + AltoPiso / 2f, 39.9f), "Granito");
            Tramo($"Tramo_{k}_B", esc, 5.6f, 7.4f, 38.5f, 34.5f, y + AltoPiso / 2f, y + AltoPiso);
        }
    }

    // Torre de emergencia exterior detrás de los baños (x -2..2, z -13..-6).
    // Rellano de 1.5 m frente a la puerta de cada piso, tramos en U y salida a la calle en planta baja.
    static void ConstruirEscaleraEmergencia(Transform raiz)
    {
        Transform esc = Grupo("EscaleraEmergencia", raiz);
        float alto = Niveles * AltoPiso;
        const float zRellano = -7.5f, zDescanso = -11.5f, zFondo = -13f;

        MuroZ("Muro_Oeste", esc, -2f, zFondo, Z0, 0f, alto, "Concreto", new Hueco(-9.4f, -7.8f, AltoPuerta)); // salida a la calle
        MuroZ("Muro_Este", esc, 2f, zFondo, Z0, 0f, alto, "Concreto");
        MuroX("Muro_Fondo", esc, zFondo, -2f, 2f, 0f, alto, "Concreto");
        Caja("Techo", esc, new Vector3(-2.1f, alto - Losa, zFondo - 0.1f), new Vector3(2.1f, alto, Z0), "Concreto");
        Caja("Divisor", esc, new Vector3(-0.1f, 0f, zDescanso), new Vector3(0.1f, alto - Losa, zRellano), "Concreto");
        Caja("Piso", esc, new Vector3(-2f, -Losa, zFondo), new Vector3(2f, 0f, Z0), "Concreto");

        for (int k = 0; k < Niveles - 1; k++)
        {
            float y = k * AltoPiso;
            Tramo($"Tramo_{k}_A", esc, 0.1f, 1.9f, zRellano, zDescanso, y, y + AltoPiso / 2f);
            Caja($"Descanso_{k}", esc, new Vector3(-1.9f, y + AltoPiso / 2f - Losa, zFondo + 0.1f), new Vector3(1.9f, y + AltoPiso / 2f, zDescanso), "Concreto");
            Tramo($"Tramo_{k}_B", esc, -1.9f, -0.1f, zDescanso, zRellano, y + AltoPiso / 2f, y + AltoPiso);
            Caja($"Rellano_{k + 1}", esc, new Vector3(-1.9f, y + AltoPiso - Losa, zRellano), new Vector3(1.9f, y + AltoPiso, Z0), "Concreto");
        }
        Marcador(Grupo("Zonas_Emergencia", esc), "SalidaTorre", new Vector3(-3f, 0f, -8.6f));
    }

    // Un tramo: rampa invisible (para caminar y para el NavMesh) + escalones visibles.
    static void Tramo(string nombre, Transform padre, float xMin, float xMax, float zIni, float zFin, float yIni, float yFin)
    {
        Transform tramo = Grupo(nombre, padre);
        float dz = zFin - zIni;
        float dy = yFin - yIni;

        GameObject rampa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rampa.name = "Rampa";
        rampa.transform.SetParent(tramo, false);
        Vector3 direccion = new Vector3(0f, dy, dz);
        rampa.transform.rotation = Quaternion.LookRotation(direccion.normalized, Vector3.up);
        rampa.transform.position = new Vector3((xMin + xMax) / 2f, (yIni + yFin) / 2f, (zIni + zFin) / 2f) - rampa.transform.up * 0.1f;
        rampa.transform.localScale = new Vector3(xMax - xMin, 0.2f, direccion.magnitude);
        rampa.GetComponent<MeshRenderer>().enabled = false;
        AplicarCapa(rampa);

        const int escalones = 10;
        for (int i = 0; i < escalones; i++)
        {
            float zA = zIni + dz * i / escalones;
            float zB = zIni + dz * (i + 1) / escalones;
            float yArriba = yIni + dy * (i + 1) / escalones;
            Caja($"Escalon_{i}", tramo,
                 new Vector3(xMin, yArriba - dy / escalones - 0.15f, Mathf.Min(zA, zB)),
                 new Vector3(xMax, yArriba, Mathf.Max(zA, zB)), "Granito", false);
        }
    }

    // ---------------------------------------------------------------- Exterior

    static void ConstruirExterior(Transform raiz, Transform zonas)
    {
        Transform ext = Grupo("Exterior", raiz);
        Caja("Cesped", ext, new Vector3(-40f, -0.3f, -30f), new Vector3(40f, -0.01f, 75f), "Cesped");
        Caja("Patio", ext, new Vector3(-12f, -0.2f, Z1), new Vector3(12f, 0f, 60f), "Concreto");
        Caja("Vereda_Oeste", ext, new Vector3(-12f, -0.2f, -15f), new Vector3(X0, 0f, Z1), "Concreto");
        Caja("Vereda_Fondo", ext, new Vector3(X0, -0.2f, -15f), new Vector3(X1, 0f, -13f), "Concreto");
        Caja("PuntoEncuentro", ext, new Vector3(-6f, 0f, 48f), new Vector3(6f, 0.02f, 56f), "PuntoEncuentro", false);
        Marcador(zonas, "PuntoEncuentro", new Vector3(0f, 0f, 52f));

        // Límites invisibles del escenario
        Transform limites = Grupo("Limites", ext);
        Invisible("Limite_Oeste", limites, new Vector3(-40.5f, 0f, -30f), new Vector3(-40f, 6f, 75f));
        Invisible("Limite_Este", limites, new Vector3(40f, 0f, -30f), new Vector3(40.5f, 6f, 75f));
        Invisible("Limite_Sur", limites, new Vector3(-40f, 0f, -30.5f), new Vector3(40f, 6f, -30f));
        Invisible("Limite_Norte", limites, new Vector3(-40f, 0f, 75f), new Vector3(40f, 6f, 75.5f));
    }

    // ---------------------------------------------------------------- Ayudas

    struct Hueco
    {
        public float desde, hasta, alto;
        public Hueco(float desde, float hasta, float alto) { this.desde = desde; this.hasta = hasta; this.alto = alto; }
    }

    // Muro a lo largo de Z (x fijo), con huecos de puerta.
    static void MuroZ(string nombre, Transform padre, float x, float zA, float zB, float y, float alto, string mat, params Hueco[] huecos)
    {
        Transform muro = Grupo(nombre, padre);
        float h = Muro / 2f;
        float cursor = zA;
        foreach (Hueco hueco in huecos)
        {
            if (hueco.desde > cursor)
                Caja("Tramo", muro, new Vector3(x - h, y, cursor), new Vector3(x + h, y + alto, hueco.desde), mat);
            Caja("Dintel", muro, new Vector3(x - h, y + hueco.alto, hueco.desde), new Vector3(x + h, y + alto, hueco.hasta), mat);
            cursor = hueco.hasta;
        }
        if (zB > cursor)
            Caja("Tramo", muro, new Vector3(x - h, y, cursor), new Vector3(x + h, y + alto, zB), mat);
    }

    // Muro a lo largo de X (z fijo), con huecos de puerta.
    static void MuroX(string nombre, Transform padre, float z, float xA, float xB, float y, float alto, string mat, params Hueco[] huecos)
    {
        Transform muro = Grupo(nombre, padre);
        float h = Muro / 2f;
        float cursor = xA;
        foreach (Hueco hueco in huecos)
        {
            if (hueco.desde > cursor)
                Caja("Tramo", muro, new Vector3(cursor, y, z - h), new Vector3(hueco.desde, y + alto, z + h), mat);
            Caja("Dintel", muro, new Vector3(hueco.desde, y + hueco.alto, z - h), new Vector3(hueco.hasta, y + alto, z + h), mat);
            cursor = hueco.hasta;
        }
        if (xB > cursor)
            Caja("Tramo", muro, new Vector3(cursor, y, z - h), new Vector3(xB, y + alto, z + h), mat);
    }

    static GameObject Caja(string nombre, Transform padre, Vector3 min, Vector3 max, string mat, bool colision = true)
    {
        GameObject caja = GameObject.CreatePrimitive(PrimitiveType.Cube);
        caja.name = nombre;
        caja.transform.SetParent(padre, false);
        caja.transform.position = (min + max) / 2f;
        caja.transform.localScale = max - min;
        caja.GetComponent<MeshRenderer>().sharedMaterial = materiales[mat];
        if (!colision)
        {
            Object.DestroyImmediate(caja.GetComponent<BoxCollider>());
            caja.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        AplicarCapa(caja);
        return caja;
    }

    static void Invisible(string nombre, Transform padre, Vector3 min, Vector3 max)
    {
        GameObject caja = Caja(nombre, padre, min, max, "Concreto");
        Object.DestroyImmediate(caja.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(caja.GetComponent<MeshFilter>());
    }

    static Transform Grupo(string nombre, Transform padre)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(padre, false);
        AplicarCapa(g);
        return g.transform;
    }

    static void Marcador(Transform zonas, string nombre, Vector3 posicion)
    {
        GameObject m = new GameObject(nombre);
        m.transform.SetParent(zonas, false);
        m.transform.position = posicion;
    }

    static void AplicarCapa(GameObject go)
    {
        if (capaEscenario >= 0)
            go.layer = capaEscenario;
    }

    static void CrearMateriales()
    {
        materiales = new Dictionary<string, Material>();
        const string carpeta = "Assets/Materiales/FICCT";
        if (!AssetDatabase.IsValidFolder(carpeta))
            AssetDatabase.CreateFolder("Assets/Materiales", "FICCT");

        Material(carpeta, "Ceramica", "#A7ABAF", 0.35f);
        Material(carpeta, "Pared", "#EDEDE9", 0.1f);
        Material(carpeta, "ParedGris", "#4B4B50", 0.1f);
        Material(carpeta, "Ascensor", "#D9D2BD", 0.4f);
        Material(carpeta, "Madera", "#6A3A22", 0.3f);
        Material(carpeta, "Granito", "#6F6A63", 0.45f);
        Material(carpeta, "Concreto", "#9C9C97", 0.1f);
        Material(carpeta, "Cesped", "#5D8A3A", 0.05f);
        Material(carpeta, "PuntoEncuentro", "#2E9E4F", 0.1f);
        Material(carpeta, "Monitor", "#1C1C1F", 0.6f);
        Material fluo = Material(carpeta, "Fluorescente", "#FFFFFF", 0.2f);
        fluo.EnableKeyword("_EMISSION");
        fluo.SetColor("_EmissionColor", Color.white * 1.5f);
        fluo.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(fluo);
        AssetDatabase.SaveAssets();
    }

    static Material Material(string carpeta, string nombre, string hex, float suavidad)
    {
        string ruta = $"{carpeta}/Mat_{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        ColorUtility.TryParseHtmlString(hex, out Color color);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", suavidad);
        EditorUtility.SetDirty(m);
        materiales[nombre] = m;
        return m;
    }
}
