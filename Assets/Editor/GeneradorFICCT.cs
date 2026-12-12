using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

// Genera el edificio de la FICCT: planta baja + 4 pisos.
// Menú: FICCT > Generar edificio. Borra y vuelve a crear el objeto "FICCT".
//
// Ejes: el pasillo va a lo largo de Z. Mirando hacia +Z (hacia las oficinas):
//   izquierda (-X): ascensores y, afuera, el estacionamiento.
//   derecha  (+X): escalera y, afuera, la plaza (punto de encuentro).
//   atrás    (-Z): baños y escalera de emergencia exterior.
// Pisos 1-4: aulas z 0..28 | ascensores (izq) y escalera (der) z 28..34 | frente z 34..40
//   (piso 1: balcón, pisos 2-3: oficinas, piso 4: auditorio).
// Planta baja: hall de ascensores, Centro Interno, Sala de Docentes, biblioteca y pasillo techado.
public static class GeneradorFICCT
{
    const float AltoPiso = 3.5f;
    const float Losa = 0.2f;
    const float Muro = 0.2f;
    const float AltoMuro = AltoPiso - Losa;
    const float AltoPuerta = 2.1f;
    const int Niveles = 5;

    const float X0 = -9.5f, X1 = 9.5f;
    const float Z0 = -6f, Z1 = 40f;
    const float MedioPasillo = 1.5f;
    const float ZBloque = 28f, ZFrente = 34f;   // banda ascensores/escalera y banda del frente
    const float XTramos = 3.1f;                 // desde aquí empiezan los tramos de la escalera
    static readonly float[] LimitesAulas = { 0f, 7f, 14f, 21f, 28f };

    static Dictionary<string, Material> materiales;
    static int capaEscenario;

    [MenuItem("FICCT/Generar edificio")]
    public static void Generar()
    {
        CrearMateriales();
        capaEscenario = LayerMask.NameToLayer("Escenario");

        GameObject viejo = GameObject.Find("FICCT");
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);

        GameObject raiz = new GameObject("FICCT");
        Undo.RegisterCreatedObjectUndo(raiz, "Generar FICCT");
        Transform zonas = Grupo("Zonas", raiz.transform);

        ConstruirPlantaBaja(raiz.transform, zonas);
        for (int k = 1; k < Niveles; k++) ConstruirPiso(k, raiz.transform, zonas);

        Transform techo = Grupo("Techo", raiz.transform);
        float yTecho = Niveles * AltoPiso;
        Caja("Losa_Techo", techo, new Vector3(X0 - 0.1f, yTecho - Losa, Z0), new Vector3(X1 + 0.1f, yTecho, Z1 + 0.1f), "Concreto");

        ConstruirEscaleraInterior(raiz.transform);
        ConstruirEscaleraEmergencia(raiz.transform);
        ConstruirExterior(raiz.transform, zonas);

        NavMeshSurface superficie = raiz.AddComponent<NavMeshSurface>();
        superficie.collectObjects = CollectObjects.Children;
        superficie.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        superficie.BuildNavMesh();
        Debug.Log("FICCT generada: planta baja + 4 pisos, NavMesh horneado.");
    }

    // ================================================================ Partes comunes

    static void BloqueAscensores(Transform nivel, float y, float xMin = X0)
    {
        Transform asc = Grupo("Ascensores", nivel);
        Caja("Bloque", asc, new Vector3(xMin, y, ZBloque), new Vector3(-MedioPasillo, y + AltoMuro, ZFrente), "ParedGris");
        foreach (float z in new[] { 29.4f, 32.0f })
            Caja("PuertaAscensor", asc, new Vector3(-1.5f, y, z - 0.6f), new Vector3(-1.42f, y + 2.2f, z + 0.6f), "Ascensor", false);
    }

    // Caja de la escalera: abierta hacia el pasillo (se baja directo desde el piso, sin muro ni puerta).
    static void MurosEscalera(Transform muros, float y)
    {
        MuroX("Muro_Escalera_Frente", muros, ZFrente, MedioPasillo, X1, y, AltoMuro, "Pared");
        MuroX("Muro_Escalera_Atras", muros, ZBloque, MedioPasillo, X1, y, AltoMuro, "Pared");
    }

    // ================================================================ Planta baja

    // Planta baja según el croquis: entrada principal al frente, Sala de Docentes y escalera del lado
    // de la plaza, ascensores sueltos en el hall, Cajas y Centro Interno detrás de la escalera,
    // biblioteca al fondo, pilares del lado del estacionamiento y pasillo trasero hacia la plaza.
    static void ConstruirPlantaBaja(Transform raiz, Transform zonas)
    {
        const float y = 0f;
        Transform nivel = Grupo("PlantaBaja", raiz);
        Transform muros = Grupo("Muros", nivel);
        Transform mob = Grupo("Mobiliario", nivel);

        Caja("Losa", nivel, new Vector3(X0, y - Losa, Z0), new Vector3(X1, y, Z1), "Ceramica");

        // Fondo: puerta a la escalera de emergencia. Lado plaza: muro con el pasillo trasero hacia la plaza.
        MuroX("Muro_Fondo", muros, Z0, X0, X1, y, AltoMuro, "Pared", new Hueco(-0.6f, 0.6f, AltoPuerta));
        MuroZ("Muro_Este", muros, X1, Z0, Z1, y, AltoMuro, "Pared", new Hueco(-5.9f, -3.1f, AltoMuro));

        // Ascensores: bloque suelto en el hall, de frente al bajar la escalera.
        BloqueAscensores(nivel, y, -5.5f);

        // Sala de Docentes: frente, lado plaza. La entrada mira a la escalera.
        MuroX("Muro_SalaDocentes_Escalera", muros, ZFrente, MedioPasillo, X1, y, AltoMuro, "Pared", new Hueco(2.0f, 3.0f, AltoPuerta));
        MuroZ("Muro_SalaDocentes_Hall", muros, MedioPasillo, ZFrente, 38f, y, AltoMuro, "Pared");
        MuroX("Muro_SalaDocentes_Frente", muros, 38f, MedioPasillo, X1, y, AltoMuro, "Pared");
        Cartel(mob, "SALA DE DOCENTES", new Vector3(5.5f, 2.6f, 33.88f), 0f);
        Banca(mob, new Vector3(5.5f, y, 39.2f), 4f, true);

        // Detrás de la escalera: Cajas (oficina con ventanillas) y Centro Interno, con las puertas hacia la escalera.
        MuroX("Muro_Cajas_Centro_Escalera", muros, ZBloque, -MedioPasillo, X1, y, AltoMuro, "Pared",
              new Hueco(0f, 1f, AltoPuerta), new Hueco(4.2f, 5.2f, AltoPuerta));
        MuroZ("Muro_Cajas_Hall", muros, -MedioPasillo, 18f, ZBloque, y, AltoMuro, "Pared",
              new Hueco(19.5f, 21.3f, 1.9f, 1.0f), new Hueco(22.8f, 24.6f, 1.9f, 1.0f));
        MuroZ("Muro_Cajas_Centro", muros, 3.5f, 18f, ZBloque, y, AltoMuro, "Pared");
        Cartel(mob, "CAJAS", new Vector3(0.5f, 2.6f, 28.12f), 180f);
        Cartel(mob, "CENTRO INTERNO", new Vector3(4.7f, 2.6f, 28.12f), 180f);
        Mesa(mob, new Vector3(-1.4f, y, 19.3f), new Vector3(-0.8f, y, 24.8f));   // mostrador de las ventanillas

        // Biblioteca al fondo, con dos puertas de blindex hacia el pasillo techado.
        MuroX("Muro_Biblioteca_Frente", muros, 18f, -2f, X1, y, AltoMuro, "Pared");
        MuroZ("Muro_Biblioteca_Pasillo", muros, -2f, -3f, 18f, y, AltoMuro, "Pared",
              new Hueco(1.6f, 3.4f, AltoPuerta), new Hueco(7.6f, 9.4f, AltoPuerta));
        MuroX("Muro_Biblioteca_Fondo", muros, -3f, -2f, X1, y, AltoMuro, "Pared");
        foreach (float z in new[] { 1.6f, 3.4f, 7.6f, 9.4f })
            Caja("MarcoBlindex", mob, new Vector3(-2.1f, y, z - 0.04f), new Vector3(-1.9f, y + AltoPuerta, z + 0.04f), "Metal", false);
        string[] carreras = { "PanelAzul", "PanelVerde", "PanelRojo", "PanelCeleste" };
        for (int i = 0; i < carreras.Length; i++)
        {
            float z = 10.2f + i * 1.9f;
            Caja("PanelCarrera", mob, new Vector3(-2.16f, 0.3f, z), new Vector3(-2.12f, 2.8f, z + 1.6f), carreras[i], false);
        }
        Cartel(mob, "BIBLIOTECA", new Vector3(-2.18f, 2.6f, 5.5f), 90f);
        for (int i = 0; i < 4; i++)
            Caja("Estante", mob, new Vector3(8.9f, y, 0f + i * 4f), new Vector3(9.4f, y + 2.2f, 2.8f + i * 4f), "Madera");
        Mesa(mob, new Vector3(2f, y, 3f), new Vector3(6f, y, 4.2f));
        Mesa(mob, new Vector3(2f, y, 10f), new Vector3(6f, y, 11.2f));

        // Pilares del lado del estacionamiento (el resto es hall abierto y techado).
        foreach (float z in new[] { 37f, 30f, 22.5f, 12.5f, 2f, -4.5f })
            Caja("Pilar", mob, new Vector3(-9.6f, y, z - 0.4f), new Vector3(-8.8f, y + AltoMuro, z + 0.4f), "ParedGris");

        // Asientos del frente.
        foreach (float z in new[] { 35.6f, 37.1f, 38.6f })
            Banca(mob, new Vector3(-5f, y, z), 4f, true);

        Marcador(zonas, "PB_Hall", new Vector3(0f, y, 31f));
        Marcador(zonas, "PB_Escalera", new Vector3(2.3f, y, 30f));
        Marcador(zonas, "PB_SalidaEmergencia", new Vector3(0f, y, -5.2f));
        Marcador(zonas, "PB_Centro", new Vector3(-6f, y, 12f));
        Marcador(zonas, "PB_Biblioteca", new Vector3(3.5f, y, 7f));
        LucesTecho(nivel, y);
    }

    // ================================================================ Pisos 1 a 4

    static void ConstruirPiso(int k, Transform raiz, Transform zonas)
    {
        float y = k * AltoPiso;
        string p = "P" + k;
        Transform nivel = Grupo($"Piso_{k}", raiz);
        Transform muros = Grupo("Muros", nivel);
        Transform mob = Grupo("Mobiliario", nivel);

        // Losa con el hueco de los tramos de la escalera.
        Caja("Losa", nivel, new Vector3(X0, y - Losa, Z0), new Vector3(X1, y, ZBloque), "Ceramica");
        Caja("Losa_Escalera", nivel, new Vector3(X0, y - Losa, ZBloque), new Vector3(XTramos, y, ZFrente), "Ceramica");
        Caja("Losa_Frente", nivel, new Vector3(X0, y - Losa, ZFrente), new Vector3(X1, y, Z1), "Ceramica");

        bool balcon = k == 1;
        bool mesas = k == 1 || k == 2;
        float zFinLados = balcon ? ZFrente : Z1;

        // Muros exteriores con ventanas
        MuroZ("Muro_Oeste", muros, X0, Z0, zFinLados, y, AltoMuro, "Pared", Ventanas(false));
        MuroZ("Muro_Este", muros, X1, Z0, zFinLados, y, AltoMuro, "Pared", Ventanas(mesas));
        if (!balcon) MuroX("Muro_Frente", muros, Z1, X0, X1, y, AltoMuro, "Pared");
        MuroX("Muro_Fondo", muros, Z0, X0, X1, y, AltoMuro, "Pared", new Hueco(-0.6f, 0.6f, AltoPuerta));

        BloqueAscensores(nivel, y);
        MurosEscalera(muros, y);
        Marcador(zonas, p + "_Hall", new Vector3(0f, y, 31f));
        Marcador(zonas, p + "_Escalera", new Vector3(2.3f, y, 30f));
        Marcador(zonas, p + "_SalidaEmergencia", new Vector3(0f, y, -5.2f));

        // Fondo del pasillo: puerta de vidrio doble hacia balcón / oficinas / auditorio.
        MuroX("Muro_Frente_Pasillo", muros, ZFrente, -MedioPasillo, MedioPasillo, y, AltoMuro, "Vidrio", new Hueco(-1.1f, 1.1f, 2.3f));

        if (balcon) Balcon(mob, y, zonas, p);
        else if (k == 4) Auditorio(mob, y, zonas, p);
        else
        {
            Oficinas(mob, y);
            Marcador(zonas, p + "_Oficinas", new Vector3(0f, y, 36.5f));
        }

        for (int lado = -1; lado <= 1; lado += 2)
        {
            string sufijo = lado < 0 ? "Izq" : "Der";
            float xPasillo = lado * MedioPasillo;
            float xFondo = lado * 9.5f;
            float xCentro = lado * 5.5f;

            for (int i = 0; i < 4; i++)
            {
                float a = LimitesAulas[i], b = LimitesAulas[i + 1];
                bool espacioEspecial = lado > 0 && i == 0; // junto al baño de hombres

                if (espacioEspecial && mesas)
                {
                    EspacioMesas(mob, y);
                    Marcador(zonas, p + "_Mesas", new Vector3(xCentro, y, (a + b) / 2f));
                    continue;
                }

                MuroZ($"Muro_Aula_{sufijo}{i + 1}", muros, xPasillo, a, b, y, AltoMuro, "Pared", new Hueco(b - 1.6f, b - 0.6f, AltoPuerta));
                bool lab = espacioEspecial && k == 4;
                string nombre = lab ? p + "_Laboratorio" : $"{p}_Aula_{sufijo}{i + 1}";
                Marcador(zonas, nombre, new Vector3(xCentro, y, (a + b) / 2f));
                Marcador(zonas, nombre + "_Puerta", new Vector3(lado * 0.8f, y, b - 1.1f));
                if (!lab) Pupitres(mob, lado, a, y);
            }

            // Divisiones entre aulas (la de z = 28 ya la ponen el bloque de ascensores y la caja de la escalera).
            foreach (float z in LimitesAulas)
            {
                if (z >= ZBloque) continue;
                MuroX($"Division_{sufijo}_{z}", muros, z, Mathf.Min(xPasillo, xFondo), Mathf.Max(xPasillo, xFondo), y, AltoMuro, "Pared");
            }

            string bano = lado < 0 ? "BanoMujeres" : "BanoHombres";
            MuroZ($"Muro_{bano}", muros, xPasillo, Z0, 0f, y, AltoMuro, "Pared", new Hueco(-2.2f, -1.2f, AltoPuerta));
            Marcador(zonas, $"{p}_{bano}", new Vector3(xCentro, y, -3f));
        }

        for (int i = 0; i <= 4; i++)
            Marcador(zonas, $"{p}_Pasillo_{i}", new Vector3(0f, y, -3f + i * 7.5f));

        if (k == 4)
        {
            Laboratorio(mob, y);
            Baranda(mob, new Vector3(XTramos, y, 31.2f), new Vector3(XTramos + 0.1f, y, 33.9f));
        }
        LucesTecho(nivel, y);
    }

    // Ventanas altas en las aulas; en el espacio de mesas, un ventanal más grande.
    static Hueco[] Ventanas(bool ventanalMesas)
    {
        var lista = new List<Hueco>();
        if (ventanalMesas) lista.Add(new Hueco(0.8f, 6.2f, 2.6f, 0.9f));
        else lista.Add(new Hueco(1.5f, 5.5f, 2.6f, 1.4f));
        for (float z = 8.5f; z < ZBloque; z += 7f) lista.Add(new Hueco(z, z + 4f, 2.6f, 1.4f));
        return lista.ToArray();
    }

    static void Balcon(Transform mob, float y, Transform zonas, string p)
    {
        Baranda(mob, new Vector3(X0, y, Z1 - 0.1f), new Vector3(X1, y, Z1));
        Baranda(mob, new Vector3(X0, y, ZFrente), new Vector3(X0 + 0.1f, y, Z1));
        Baranda(mob, new Vector3(X1 - 0.1f, y, ZFrente), new Vector3(X1, y, Z1));
        Caja("Columna", mob, new Vector3(-4.5f, y, 37.6f), new Vector3(-3.9f, y + AltoMuro, 38.2f), "Pared");
        Caja("Columna", mob, new Vector3(3.9f, y, 37.6f), new Vector3(4.5f, y + AltoMuro, 38.2f), "Pared");
        Banca(mob, new Vector3(-6.5f, y, 36.2f), 4.5f, true);
        Banca(mob, new Vector3(0f, y, 38.6f), 5f, true);
        Banca(mob, new Vector3(6.5f, y, 36.2f), 4.5f, true);
        Basurero(mob, new Vector3(-2.2f, y, 35f), "Amarillo");
        Basurero(mob, new Vector3(2.2f, y, 35f), "Verde");
        Marcador(zonas, p + "_Balcon", new Vector3(0f, y, 36.5f));
    }

    static void Baranda(Transform padre, Vector3 min, Vector3 max)
    {
        Transform b = Grupo("Baranda", padre);
        Caja("Pasamanos", b, new Vector3(min.x, min.y + 0.95f, min.z), new Vector3(max.x, min.y + 1.05f, max.z), "Madera", false);
        for (int i = 1; i <= 3; i++)
            Caja("Barra", b, new Vector3(min.x, min.y + 0.22f * i, min.z), new Vector3(max.x, min.y + 0.22f * i + 0.03f, max.z), "Metal", false);
        Invisible("Colision", b, min, new Vector3(max.x, min.y + 1.1f, max.z));
    }

    static void Oficinas(Transform mob, float y)
    {
        Caja("Division", mob, new Vector3(3.9f, y, ZFrente), new Vector3(4.1f, y + AltoMuro, 38f), "Pared");
        Caja("Division", mob, new Vector3(-4.1f, y, ZFrente), new Vector3(-3.9f, y + AltoMuro, 38f), "Pared");
        Mesa(mob, new Vector3(-7.5f, y, 37.5f), new Vector3(-5f, y, 38.3f));
        Mesa(mob, new Vector3(5f, y, 37.5f), new Vector3(7.5f, y, 38.3f));
        Mesa(mob, new Vector3(-1.2f, y, 38.6f), new Vector3(1.2f, y, 39.4f));
    }

    // Auditorio del piso 4: filas de sillas con paleta mirando a la pizarra, cortinas azules.
    static void Auditorio(Transform mob, float y, Transform zonas, string p)
    {
        Caja("Pizarra", mob, new Vector3(-9.38f, y + 0.9f, 35f), new Vector3(-9.34f, y + 2.2f, 39f), "Pizarra", false);
        Caja("Cortinas", mob, new Vector3(-8f, y + 0.5f, 39.8f), new Vector3(9.3f, y + 3.1f, 39.88f), "Cortina", false);
        for (float x = -6.5f; x <= 8f; x += 1.3f)
            for (float z = 34.9f; z <= 39.2f; z += 0.85f)
            {
                if (Mathf.Abs(x) < 0.9f) continue;   // pasillo central
                Silla(mob, new Vector3(x, y, z));
            }
        Marcador(zonas, p + "_Auditorio", new Vector3(0f, y, 37f));
    }

    static void Silla(Transform padre, Vector3 pos)
    {
        Transform s = Grupo("Silla", padre);
        Caja("Asiento", s, pos + new Vector3(-0.22f, 0.42f, -0.22f), pos + new Vector3(0.22f, 0.47f, 0.22f), "SillaAzul", false);
        Caja("Respaldo", s, pos + new Vector3(0.18f, 0.47f, -0.22f), pos + new Vector3(0.22f, 0.9f, 0.22f), "SillaAzul", false);
        Caja("Paleta", s, pos + new Vector3(-0.3f, 0.7f, 0.1f), pos + new Vector3(0.05f, 0.73f, 0.35f), "Blanco", false);
        Caja("Patas", s, pos + new Vector3(-0.2f, 0f, -0.2f), pos + new Vector3(0.2f, 0.42f, 0.2f), "Metal", false);
    }

    // Espacio de mesas junto al baño de hombres (pisos 1 y 2).
    static void EspacioMesas(Transform mob, float y)
    {
        Mesa(mob, new Vector3(8.7f, y, 0.6f), new Vector3(9.4f, y, 6.4f));
        Banca(mob, new Vector3(8f, y, 3.5f), 5.6f, false);
        Mesa(mob, new Vector3(3.5f, y, 6.2f), new Vector3(8f, y, 6.9f));
        Banca(mob, new Vector3(5.75f, y, 5.5f), 4.4f, true);
        Banca(mob, new Vector3(4.2f, y, 2.8f), 3.5f, false);
        Caja("Bebedero", mob, new Vector3(2.0f, y, 0.15f), new Vector3(2.4f, y + 1.1f, 0.5f), "Metal");
    }

    // Pupitres sin colisión (no estorban al NavMesh).
    static void Pupitres(Transform mob, int lado, float zAula, float y)
    {
        for (int f = 0; f < 3; f++)
            for (int c = 0; c < 3; c++)
                Silla(mob, new Vector3(lado * (3.6f + c * 1.6f), y, zAula + 1.6f + f * 1.5f));
    }

    static void Laboratorio(Transform mob, float y)
    {
        Transform lab = Grupo("Laboratorio", mob);
        for (int fila = 0; fila < 3; fila++)
        {
            float z = 1.6f + fila * 2.1f;
            Mesa(lab, new Vector3(3.2f, y, z - 0.35f), new Vector3(8.8f, y, z + 0.35f));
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
            Caja("Tubo", luces, new Vector3(-0.05f, y + AltoMuro - 0.06f, z - 0.6f), new Vector3(0.05f, y + AltoMuro, z + 0.6f), "Fluorescente", false);
    }

    // ================================================================ Escaleras

    // Escalera en U dentro de la caja derecha (x 1.5..9.5, z 28..34):
    // rellano junto al pasillo (x 1.6..3.1), tramo A hacia +X, descanso al fondo, tramo B de vuelta.
    static void ConstruirEscaleraInterior(Transform raiz)
    {
        Transform esc = Grupo("EscaleraInterior", raiz);
        Caja("Divisor", esc, new Vector3(XTramos, 0f, 30.8f), new Vector3(7.1f, Niveles * AltoPiso - Losa, 31.2f), "Pared");
        for (int k = 0; k < Niveles - 1; k++)
        {
            float y = k * AltoPiso;
            TramoX($"Tramo_{k}_A", esc, XTramos, 7.1f, 31.2f, 33.9f, y, y + AltoPiso / 2f);
            Caja($"Descanso_{k}", esc, new Vector3(7.1f, y + AltoPiso / 2f - Losa, 28.1f), new Vector3(9.4f, y + AltoPiso / 2f, 33.9f), "Granito");
            TramoX($"Tramo_{k}_B", esc, 7.1f, XTramos, 28.1f, 30.8f, y + AltoPiso / 2f, y + AltoPiso);
        }
        Caja("Casilleros", esc, new Vector3(9.0f, 0f, 28.3f), new Vector3(9.4f, 1.6f, 29.6f), "ParedGris");
    }

    // Torre de emergencia exterior detrás de los baños (x -2..2, z -13..-6).
    static void ConstruirEscaleraEmergencia(Transform raiz)
    {
        Transform esc = Grupo("EscaleraEmergencia", raiz);
        float alto = Niveles * AltoPiso;
        const float zRellano = -7.5f, zDescanso = -11.5f, zFondo = -13f;

        MuroZ("Muro_Oeste", esc, -2f, zFondo, Z0, 0f, alto, "Concreto", new Hueco(-9.4f, -7.8f, AltoPuerta));
        MuroZ("Muro_Este", esc, 2f, zFondo, Z0, 0f, alto, "Concreto");
        MuroX("Muro_Fondo", esc, zFondo, -2f, 2f, 0f, alto, "Concreto");
        Caja("Techo", esc, new Vector3(-2.1f, alto - Losa, zFondo - 0.1f), new Vector3(2.1f, alto, Z0), "Concreto");
        Caja("Divisor", esc, new Vector3(-0.1f, 0f, zDescanso), new Vector3(0.1f, alto - Losa, zRellano), "Concreto");
        Caja("Piso", esc, new Vector3(-2f, -Losa, zFondo), new Vector3(2f, 0f, Z0), "Concreto");

        for (int k = 0; k < Niveles - 1; k++)
        {
            float y = k * AltoPiso;
            TramoZ($"Tramo_{k}_A", esc, 0.1f, 1.9f, zRellano, zDescanso, y, y + AltoPiso / 2f);
            Caja($"Descanso_{k}", esc, new Vector3(-1.9f, y + AltoPiso / 2f - Losa, zFondo + 0.1f), new Vector3(1.9f, y + AltoPiso / 2f, zDescanso), "Concreto");
            TramoZ($"Tramo_{k}_B", esc, -1.9f, -0.1f, zDescanso, zRellano, y + AltoPiso / 2f, y + AltoPiso);
            Caja($"Rellano_{k + 1}", esc, new Vector3(-1.9f, y + AltoPiso - Losa, zRellano), new Vector3(1.9f, y + AltoPiso, Z0), "Concreto");
        }
        Marcador(Grupo("Zonas_Emergencia", esc), "SalidaTorre", new Vector3(-3f, 0f, -8.6f));
    }

    // Tramo que avanza en X (de xIni a xFin), con ancho entre zMin y zMax.
    static void TramoX(string nombre, Transform padre, float xIni, float xFin, float zMin, float zMax, float yIni, float yFin)
    {
        Transform tramo = Grupo(nombre, padre);
        Rampa(tramo, new Vector3(xFin - xIni, yFin - yIni, 0f), zMax - zMin,
              new Vector3((xIni + xFin) / 2f, (yIni + yFin) / 2f, (zMin + zMax) / 2f));
        const int n = 10;
        for (int i = 0; i < n; i++)
        {
            float xA = xIni + (xFin - xIni) * i / n, xB = xIni + (xFin - xIni) * (i + 1) / n;
            float yArriba = yIni + (yFin - yIni) * (i + 1) / n;
            Caja($"Escalon_{i}", tramo, new Vector3(Mathf.Min(xA, xB), yArriba - (yFin - yIni) / n - 0.15f, zMin),
                 new Vector3(Mathf.Max(xA, xB), yArriba, zMax), "Granito", false);
        }
    }

    // Tramo que avanza en Z (de zIni a zFin), con ancho entre xMin y xMax.
    static void TramoZ(string nombre, Transform padre, float xMin, float xMax, float zIni, float zFin, float yIni, float yFin)
    {
        Transform tramo = Grupo(nombre, padre);
        Rampa(tramo, new Vector3(0f, yFin - yIni, zFin - zIni), xMax - xMin,
              new Vector3((xMin + xMax) / 2f, (yIni + yFin) / 2f, (zIni + zFin) / 2f));
        const int n = 10;
        for (int i = 0; i < n; i++)
        {
            float zA = zIni + (zFin - zIni) * i / n, zB = zIni + (zFin - zIni) * (i + 1) / n;
            float yArriba = yIni + (yFin - yIni) * (i + 1) / n;
            Caja($"Escalon_{i}", tramo, new Vector3(xMin, yArriba - (yFin - yIni) / n - 0.15f, Mathf.Min(zA, zB)),
                 new Vector3(xMax, yArriba, Mathf.Max(zA, zB)), "Granito", false);
        }
    }

    // Rampa invisible: es lo que se pisa (jugador y NavMesh); los escalones son solo visuales.
    static void Rampa(Transform tramo, Vector3 direccion, float ancho, Vector3 centro)
    {
        GameObject rampa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rampa.name = "Rampa";
        rampa.transform.SetParent(tramo, false);
        rampa.transform.rotation = Quaternion.LookRotation(direccion.normalized, Vector3.up);
        rampa.transform.position = centro - rampa.transform.up * 0.1f;
        rampa.transform.localScale = new Vector3(ancho, 0.2f, direccion.magnitude);
        rampa.GetComponent<MeshRenderer>().enabled = false;
        AplicarCapa(rampa);
    }

    // ================================================================ Exterior

    static void ConstruirExterior(Transform raiz, Transform zonas)
    {
        Transform ext = Grupo("Exterior", raiz);
        Caja("Cesped", ext, new Vector3(-40f, -0.3f, -30f), new Vector3(40f, -0.01f, 75f), "Cesped");

        Caja("Frente", ext, new Vector3(-14f, -0.2f, Z1), new Vector3(33f, 0f, 56f), "Ladrillo");
        Caja("Plaza", ext, new Vector3(X1, -0.2f, -16f), new Vector3(33f, 0f, Z1), "Ladrillo");
        Caja("Estacionamiento", ext, new Vector3(-22f, -0.2f, -16f), new Vector3(X0, 0f, Z1), "Concreto");
        Caja("Vereda_Fondo", ext, new Vector3(X0, -0.2f, -16f), new Vector3(X1, 0f, -13f), "Ladrillo");

        // Punto de encuentro en la plaza (lado de la escalera).
        Caja("PuntoEncuentro", ext, new Vector3(15f, 0f, 8f), new Vector3(27f, 0.02f, 22f), "PuntoEncuentro", false);
        Marcador(zonas, "PuntoEncuentro", new Vector3(21f, 0f, 15f));

        Transform plaza = Grupo("Plaza_Mobiliario", ext);
        for (float z = -12f; z <= 36f; z += 8f)
        {
            Arbol(plaza, new Vector3(12.5f, 0f, z));
            Arbol(plaza, new Vector3(30f, 0f, z + 4f));
        }
        Banca(plaza, new Vector3(17f, 0f, 26f), 3f, true);
        Banca(plaza, new Vector3(25f, 0f, 26f), 3f, true);
        Banca(plaza, new Vector3(17f, 0f, 4f), 3f, true);
        Banca(plaza, new Vector3(25f, 0f, 4f), 3f, true);
        for (float z = -8f; z <= 36f; z += 11f) Farola(plaza, new Vector3(28.5f, 0f, z));

        Transform cerco = Grupo("CercoCancha", ext);
        for (float z = -15f; z <= 55f; z += 5f)
            Caja("Poste", cerco, new Vector3(33f, 0f, z - 0.1f), new Vector3(33.2f, 5f, z + 0.1f), "Metal", false);
        Caja("Malla", cerco, new Vector3(33.05f, 0.6f, -15f), new Vector3(33.1f, 5f, 55f), "Malla", false);
        Invisible("Colision", cerco, new Vector3(33f, 0f, -16f), new Vector3(33.3f, 5f, 56f));
        Caja("Cancha", ext, new Vector3(33.3f, -0.15f, -15f), new Vector3(40f, 0.01f, 55f), "Cancha", false);

        Transform est = Grupo("Estacionamiento_Mobiliario", ext);
        string[] colores = { "AutoBlanco", "AutoGris", "AutoRojo", "AutoAzul" };
        float[] zs = { 6f, 12f, 18f, 24f };
        for (int i = 0; i < zs.Length; i++) Auto(est, new Vector3(-15f, 0f, zs[i]), colores[i]);
        for (int i = 0; i < 3; i++)
        {
            float z = 32f + i * 1.2f;
            Caja("Mastil", est, new Vector3(-11.05f, 0f, z - 0.05f), new Vector3(-10.95f, 7f, z + 0.05f), "Metal", false);
            Caja("Bandera", est, new Vector3(-11.02f, 5.2f, z), new Vector3(-10.98f, 6.8f, z + 1.0f), i == 0 ? "PanelRojo" : i == 1 ? "Amarillo" : "Verde", false);
        }

        Transform limites = Grupo("Limites", ext);
        Invisible("Limite_Oeste", limites, new Vector3(-40.5f, 0f, -30f), new Vector3(-40f, 6f, 75f));
        Invisible("Limite_Este", limites, new Vector3(40f, 0f, -30f), new Vector3(40.5f, 6f, 75f));
        Invisible("Limite_Sur", limites, new Vector3(-40f, 0f, -30.5f), new Vector3(40f, 6f, -30f));
        Invisible("Limite_Norte", limites, new Vector3(-40f, 0f, 75f), new Vector3(40f, 6f, 75.5f));
    }

    static void Arbol(Transform padre, Vector3 pos)
    {
        Transform a = Grupo("Arbol", padre);
        GameObject tronco = Primitiva(PrimitiveType.Cylinder, "Tronco", a, "Tronco");
        tronco.transform.position = pos + new Vector3(0f, 1.5f, 0f);
        tronco.transform.localScale = new Vector3(0.35f, 1.5f, 0.35f);
        GameObject copa = Primitiva(PrimitiveType.Sphere, "Copa", a, "Copa");
        Object.DestroyImmediate(copa.GetComponent<Collider>());
        copa.transform.position = pos + new Vector3(0f, 4.2f, 0f);
        copa.transform.localScale = new Vector3(4.5f, 3f, 4.5f);
    }

    // Auto estacionado (de frente al edificio): carrocería, cabina con vidrios, 4 ruedas y faros.
    static void Auto(Transform padre, Vector3 c, string color)
    {
        Transform a = Grupo("Auto", padre);
        Caja("Carroceria", a, c + new Vector3(-2.1f, 0.3f, -0.9f), c + new Vector3(2.1f, 0.95f, 0.9f), color);
        Caja("Cabina", a, c + new Vector3(-1.1f, 0.95f, -0.8f), c + new Vector3(1.0f, 1.5f, 0.8f), color, false);
        Caja("Parabrisas", a, c + new Vector3(1.0f, 0.97f, -0.75f), c + new Vector3(1.04f, 1.45f, 0.75f), "AutoVidrio", false);
        Caja("VidrioTrasero", a, c + new Vector3(-1.14f, 0.97f, -0.75f), c + new Vector3(-1.1f, 1.45f, 0.75f), "AutoVidrio", false);
        Caja("VidrioLado", a, c + new Vector3(-0.95f, 1.0f, -0.82f), c + new Vector3(0.85f, 1.42f, 0.82f), "AutoVidrio", false);
        foreach (float x in new[] { -1.3f, 1.3f })
            foreach (float z in new[] { -0.9f, 0.9f })
            {
                GameObject rueda = Primitiva(PrimitiveType.Cylinder, "Rueda", a, "Llanta");
                Object.DestroyImmediate(rueda.GetComponent<Collider>());
                rueda.transform.position = c + new Vector3(x, 0.32f, z);
                rueda.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                rueda.transform.localScale = new Vector3(0.64f, 0.12f, 0.64f);
            }
        Caja("Faro", a, c + new Vector3(2.1f, 0.65f, -0.75f), c + new Vector3(2.13f, 0.8f, -0.45f), "Blanco", false);
        Caja("Faro", a, c + new Vector3(2.1f, 0.65f, 0.45f), c + new Vector3(2.13f, 0.8f, 0.75f), "Blanco", false);
    }

    static void Farola(Transform padre, Vector3 pos)
    {
        Caja("Farola", padre, pos + new Vector3(-0.06f, 0f, -0.06f), pos + new Vector3(0.06f, 4f, 0.06f), "Metal");
        Caja("Lampara", padre, pos + new Vector3(-0.25f, 4f, -0.25f), pos + new Vector3(0.25f, 4.4f, 0.25f), "Monitor", false);
    }

    // ================================================================ Mobiliario

    // Banca de listones de madera a lo largo de X (alongX) o de Z. El collider invisible es alto
    // para que las personas del NavMesh la rodeen en vez de pasar por encima.
    static void Banca(Transform padre, Vector3 centro, float largo, bool alongX)
    {
        Transform b = Grupo("Banca", padre);
        Vector3 medio = alongX ? new Vector3(largo / 2f, 0f, 0.25f) : new Vector3(0.25f, 0f, largo / 2f);
        Caja("Asiento", b, centro - medio + Vector3.up * 0.4f, centro + medio + Vector3.up * 0.47f, "Madera", false);
        Vector3 pata = alongX ? new Vector3(0.05f, 0f, 0.22f) : new Vector3(0.22f, 0f, 0.05f);
        Vector3 desp = alongX ? new Vector3(largo / 2f - 0.3f, 0f, 0f) : new Vector3(0f, 0f, largo / 2f - 0.3f);
        Caja("Pata", b, centro - desp - pata, centro - desp + pata + Vector3.up * 0.4f, "Metal", false);
        Caja("Pata", b, centro + desp - pata, centro + desp + pata + Vector3.up * 0.4f, "Metal", false);
        Invisible("Colision", b, centro - medio, centro + medio + Vector3.up * 0.9f);
    }

    static void Mesa(Transform padre, Vector3 min, Vector3 max)
    {
        Transform m = Grupo("Mesa", padre);
        Caja("Tablero", m, new Vector3(min.x, min.y + 0.72f, min.z), new Vector3(max.x, min.y + 0.77f, max.z), "Blanco", false);
        Caja("Pata", m, new Vector3(min.x + 0.05f, min.y, min.z + 0.05f), new Vector3(min.x + 0.1f, min.y + 0.72f, max.z - 0.05f), "Metal", false);
        Caja("Pata", m, new Vector3(max.x - 0.1f, min.y, min.z + 0.05f), new Vector3(max.x - 0.05f, min.y + 0.72f, max.z - 0.05f), "Metal", false);
        Invisible("Colision", m, min, new Vector3(max.x, min.y + 0.9f, max.z));
    }

    static void Basurero(Transform padre, Vector3 pos, string mat)
    {
        Caja("Basurero", padre, pos + new Vector3(-0.22f, 0f, -0.22f), pos + new Vector3(0.22f, 0.85f, 0.22f), mat);
    }

    // Cartel de texto sobre una pared (rotY = 90: se lee mirando hacia +X).
    static void Cartel(Transform padre, string texto, Vector3 pos, float rotY, bool crear = true)
    {
        if (!crear) return;
        GameObject g = new GameObject("Cartel_" + texto);
        g.transform.SetParent(padre, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
        var t = g.AddComponent<TMPro.TextMeshPro>();
        t.text = texto;
        t.fontSize = 1.6f;
        t.color = new Color(0.15f, 0.35f, 0.7f);
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
    }

    // ================================================================ Ayudas de construcción

    struct Hueco
    {
        public float desde, hasta, alto, antepecho;   // antepecho > 0: es una ventana (con vidrio)
        public Hueco(float desde, float hasta, float alto, float antepecho = 0f)
        { this.desde = desde; this.hasta = hasta; this.alto = alto; this.antepecho = antepecho; }
    }

    static void MuroZ(string nombre, Transform padre, float x, float zA, float zB, float y, float alto, string mat, params Hueco[] huecos)
    {
        Transform muro = Grupo(nombre, padre);
        float h = Muro / 2f;
        float cursor = zA;
        foreach (Hueco hu in huecos)
        {
            if (hu.hasta <= zA || hu.desde >= zB) continue;
            if (hu.desde > cursor) Caja("Tramo", muro, new Vector3(x - h, y, cursor), new Vector3(x + h, y + alto, hu.desde), mat);
            if (hu.antepecho > 0f)
            {
                Caja("Antepecho", muro, new Vector3(x - h, y, hu.desde), new Vector3(x + h, y + hu.antepecho, hu.hasta), mat);
                Caja("Vidrio", muro, new Vector3(x - 0.02f, y + hu.antepecho, hu.desde), new Vector3(x + 0.02f, y + hu.alto, hu.hasta), "Vidrio");
            }
            if (hu.alto < alto) Caja("Dintel", muro, new Vector3(x - h, y + hu.alto, hu.desde), new Vector3(x + h, y + alto, hu.hasta), mat);
            cursor = hu.hasta;
        }
        if (zB > cursor) Caja("Tramo", muro, new Vector3(x - h, y, cursor), new Vector3(x + h, y + alto, zB), mat);
    }

    static void MuroX(string nombre, Transform padre, float z, float xA, float xB, float y, float alto, string mat, params Hueco[] huecos)
    {
        Transform muro = Grupo(nombre, padre);
        float h = Muro / 2f;
        float cursor = xA;
        foreach (Hueco hu in huecos)
        {
            if (hu.desde > cursor) Caja("Tramo", muro, new Vector3(cursor, y, z - h), new Vector3(hu.desde, y + alto, z + h), mat);
            if (hu.alto < alto) Caja("Dintel", muro, new Vector3(hu.desde, y + hu.alto, z - h), new Vector3(hu.hasta, y + alto, z + h), mat);
            cursor = hu.hasta;
        }
        if (xB > cursor) Caja("Tramo", muro, new Vector3(cursor, y, z - h), new Vector3(xB, y + alto, z + h), mat);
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

    static GameObject Primitiva(PrimitiveType tipo, string nombre, Transform padre, string mat)
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        g.transform.SetParent(padre, false);
        g.GetComponent<Renderer>().sharedMaterial = materiales[mat];
        AplicarCapa(g);
        return g;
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
        if (capaEscenario >= 0) go.layer = capaEscenario;
    }

    // ================================================================ Materiales

    static void CrearMateriales()
    {
        materiales = new Dictionary<string, Material>();
        const string carpeta = "Assets/Materiales/FICCT";
        if (!AssetDatabase.IsValidFolder(carpeta)) AssetDatabase.CreateFolder("Assets/Materiales", "FICCT");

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
        Material(carpeta, "Ladrillo", "#A9533E", 0.1f);
        Material(carpeta, "Metal", "#9AA0A6", 0.6f);
        Material(carpeta, "Blanco", "#F2F2F2", 0.3f);
        Material(carpeta, "SillaAzul", "#2E4FA8", 0.3f);
        Material(carpeta, "Cortina", "#2B3A6B", 0.1f);
        Material(carpeta, "Pizarra", "#FAFAFA", 0.7f);
        Material(carpeta, "Amarillo", "#E0B300", 0.3f);
        Material(carpeta, "Verde", "#2E8B3E", 0.3f);
        Material(carpeta, "Azul", "#2456A6", 0.3f);
        Material(carpeta, "Tronco", "#5B4632", 0.1f);
        Material(carpeta, "Copa", "#3E7B2E", 0.05f);
        Material(carpeta, "AutoBlanco", "#E8E8E8", 0.7f);
        Material(carpeta, "AutoGris", "#7C8087", 0.7f);
        Material(carpeta, "AutoRojo", "#A8262B", 0.7f);
        Material(carpeta, "AutoAzul", "#24446E", 0.7f);
        Material(carpeta, "AutoVidrio", "#1F2833", 0.9f);
        Material(carpeta, "Llanta", "#171717", 0.2f);
        Material(carpeta, "PanelAzul", "#2F6DB5", 0.2f);
        Material(carpeta, "PanelVerde", "#5DBB3A", 0.2f);
        Material(carpeta, "PanelRojo", "#D9534F", 0.2f);
        Material(carpeta, "PanelCeleste", "#3AB0C9", 0.2f);
        Material(carpeta, "Cancha", "#4E9A3A", 0.05f);
        Transparente(Material(carpeta, "Vidrio", "#BFD9E6", 0.9f), 0.25f);
        Transparente(Material(carpeta, "Malla", "#5E6670", 0.2f), 0.35f);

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

    // Material URP Lit transparente (vidrio, malla del cerco).
    static void Transparente(Material m, float alfa)
    {
        Color c = m.GetColor("_BaseColor");
        c.a = alfa;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(m);
    }
}
