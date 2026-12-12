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
    static Texture2D texAzulejo, texLadrillo;
    static int capaEscenario;

    [MenuItem("FICCT/Generar edificio")]
    public static void Generar()
    {
        CrearMateriales();
        CrearTexturas();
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
        Cartel(mob, "SALA DE DOCENTES", new Vector3(5.5f, 2.6f, 33.82f), 0f);
        Banca(mob, new Vector3(5.5f, y, 39.2f), 4f, true);

        // Detrás de la escalera: Cajas (oficina con ventanillas) y Centro Interno, con las puertas hacia la escalera.
        MuroX("Muro_Cajas_Centro_Escalera", muros, ZBloque, -MedioPasillo, X1, y, AltoMuro, "Pared",
              new Hueco(0f, 1f, AltoPuerta), new Hueco(4.2f, 5.2f, AltoPuerta));
        MuroZ("Muro_Cajas_Hall", muros, -MedioPasillo, 18f, ZBloque, y, AltoMuro, "Pared",
              new Hueco(19.5f, 21.3f, 1.9f, 1.0f), new Hueco(22.8f, 24.6f, 1.9f, 1.0f));
        MuroZ("Muro_Cajas_Centro", muros, 3.5f, 18f, ZBloque, y, AltoMuro, "Pared");
        Cartel(mob, "CAJAS", new Vector3(0.5f, 2.6f, 28.18f), 180f);
        Cartel(mob, "CENTRO INTERNO", new Vector3(5.6f, 2.6f, 28.18f), 180f);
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
        Cartel(mob, "BIBLIOTECA", new Vector3(-2.25f, 2.6f, 5.5f), 90f);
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

        Cartel(mob, "PLANTA BAJA", new Vector3(-1.3f, 2.75f, 33.0f), -90f, true, 2.0f);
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
                if (k == 4) Laboratorio(mob, lado, a, y);
                else Pupitres(mob, lado, a, y);
                // Numeración desde la escalera, mirando el edificio desde el frente: impares a la derecha (lado -X), pares a la izquierda.
                int orden = 3 - i;
                int numero = k * 10 + (lado < 0 ? 1 : 2) + 2 * orden;
                PlacaAula(mob, lado, b - 1.6f, y, k == 4 ? $"LAB {numero}" : $"AULA {numero}");
                DiarioMural(mob, lado, a + 3f, y);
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

        // Gabinete contra incendios con su cañería roja y el número de piso junto a los ascensores.
        Caja("Gabinete", mob, new Vector3(-1.5f, y + 0.9f, 25.2f), new Vector3(-1.38f, y + 1.6f, 25.8f), "Pulsador", false);
        Caja("Vidrio", mob, new Vector3(-1.39f, y + 0.95f, 25.25f), new Vector3(-1.37f, y + 1.55f, 25.75f), "Vidrio", false);
        Caja("Caneria", mob, new Vector3(-1.48f, y, 24.9f), new Vector3(-1.4f, y + AltoMuro, 24.98f), "Pulsador", false);
        Cartel(mob, $"PISO {k}", new Vector3(-1.3f, y + 2.75f, 33.0f), -90f, true, 2.4f);

        if (k == 4)
        {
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
                Silla(mob, new Vector3(x, y, z), -90f);
            }
        Marcador(zonas, p + "_Auditorio", new Vector3(0f, y, 37f));
    }

    // Silla con paleta. rotY = 0: mira hacia +Z (el frente del aula).
    static void Silla(Transform padre, Vector3 pos, float rotY = 0f)
    {
        Transform s = Grupo("Silla", padre);
        s.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
        SillaParte("Asiento", s, new Vector3(-0.22f, 0.42f, -0.22f), new Vector3(0.22f, 0.47f, 0.22f), "SillaAzul");
        SillaParte("Respaldo", s, new Vector3(-0.22f, 0.47f, -0.22f), new Vector3(0.22f, 0.9f, -0.18f), "SillaAzul");
        SillaParte("Paleta", s, new Vector3(0.05f, 0.7f, -0.05f), new Vector3(0.32f, 0.73f, 0.3f), "Blanco");
        SillaParte("Patas", s, new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 0.42f, 0.2f), "Metal");
    }

    static void SillaParte(string nombre, Transform silla, Vector3 min, Vector3 max, string mat)
    {
        GameObject g = Caja(nombre, silla, Vector3.zero, Vector3.one, mat, false);
        g.transform.localPosition = (min + max) / 2f;
        g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = max - min;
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

    // Aula normal: pupitres mirando al frente (+Z), pizarra en la pared del frente y escritorio del docente.
    static void Pupitres(Transform mob, int lado, float zAula, float y)
    {
        for (int f = 0; f < 3; f++)
            for (int c = 0; c < 3; c++)
                Silla(mob, new Vector3(lado * (3.6f + c * 1.6f), y, zAula + 1.3f + f * 1.4f));
        FrenteAula(mob, lado, zAula, y);
    }

    static void FrenteAula(Transform mob, int lado, float zAula, float y)
    {
        float zFrente = zAula + 7f - 0.12f;
        Caja("Pizarra", mob, new Vector3(Mathf.Min(lado * 3.5f, lado * 8f), y + 0.9f, zFrente - 0.03f),
             new Vector3(Mathf.Max(lado * 3.5f, lado * 8f), y + 2.1f, zFrente), "Pizarra", false);
        Mesa(mob, new Vector3(Mathf.Min(lado * 6.4f, lado * 7.8f), y, zAula + 5.4f), new Vector3(Mathf.Max(lado * 6.4f, lado * 7.8f), y, zAula + 6.1f));
    }

    // Laboratorio de computación (todas las aulas del piso 4): mesas con computadoras y sillas.
    static void Laboratorio(Transform mob, int lado, float zAula, float y)
    {
        Transform lab = Grupo("Laboratorio", mob);
        for (int fila = 0; fila < 3; fila++)
        {
            float z = zAula + 1.6f + fila * 1.6f;
            Mesa(lab, new Vector3(Mathf.Min(lado * 3f, lado * 8.8f), y, z - 0.3f), new Vector3(Mathf.Max(lado * 3f, lado * 8.8f), y, z + 0.3f));
            for (int c = 0; c < 4; c++)
            {
                float x = lado * (3.6f + c * 1.45f);
                Caja("Monitor", lab, new Vector3(x - 0.27f, y + 0.8f, z + 0.12f), new Vector3(x + 0.27f, y + 1.15f, z + 0.16f), "Monitor", false);
                Caja("Pantalla", lab, new Vector3(x - 0.24f, y + 0.83f, z + 0.115f), new Vector3(x + 0.24f, y + 1.12f, z + 0.12f), "Pantalla", false);
                Caja("Teclado", lab, new Vector3(x - 0.2f, y + 0.775f, z - 0.15f), new Vector3(x + 0.2f, y + 0.79f, z - 0.02f), "Monitor", false);
                Caja("CPU", lab, new Vector3(x + 0.3f, y, z - 0.1f), new Vector3(x + 0.5f, y + 0.42f, z + 0.25f), "Monitor", false);
                Silla(lab, new Vector3(x, y, z - 0.65f));
            }
        }
        Caja("Pizarra", lab, new Vector3(Mathf.Min(lado * 3.5f, lado * 8f), y + 0.9f, zAula + 6.85f),
             new Vector3(Mathf.Max(lado * 3.5f, lado * 8f), y + 2.1f, zAula + 6.88f), "Pizarra", false);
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

        Vegetacion(ext);

        Transform limites = Grupo("Limites", ext);
        Invisible("Limite_Oeste", limites, new Vector3(-40.5f, 0f, -30f), new Vector3(-40f, 6f, 75f));
        Invisible("Limite_Este", limites, new Vector3(40f, 0f, -30f), new Vector3(40.5f, 6f, 75f));
        Invisible("Limite_Sur", limites, new Vector3(-40f, 0f, -30.5f), new Vector3(40f, 6f, -30f));
        Invisible("Limite_Norte", limites, new Vector3(-40f, 0f, 75f), new Vector3(40f, 6f, 75.5f));
    }

    static void Vegetacion(Transform ext)
    {
        Transform v = Grupo("Vegetacion", ext);
        Random.InitState(11);
        // Frente: árboles, palmeras, jardineras y farolas a los lados del camino de entrada.
        foreach (float x in new[] { -12f, -7f, 6f, 11f, 16f, 22f })
            Arbol(v, new Vector3(x, 0f, 51f + Random.Range(-1f, 2f)), Random.Range(0.8f, 1.25f));
        Palmera(v, new Vector3(-4f, 0f, 53f));
        Palmera(v, new Vector3(3.5f, 0f, 53.5f));
        foreach (float x in new[] { -8f, 4.5f })
        {
            Caja("Jardinera", v, new Vector3(x, 0f, 41.2f), new Vector3(x + 4f, 0.5f, 42.4f), "Concreto");
            for (int i = 0; i < 3; i++) Arbusto(v, new Vector3(x + 0.7f + i * 1.3f, 0.5f, 41.8f));
        }
        foreach (float x in new[] { -6f, 6f }) Farola(v, new Vector3(x, 0f, 46f));
        Basurero(v, new Vector3(2.5f, 0f, 44f), "Verde");
        Basurero(v, new Vector3(-2.5f, 0f, 44f), "Amarillo");
        Banca(v, new Vector3(-9f, 0f, 47f), 3f, true);
        Banca(v, new Vector3(12f, 0f, 47f), 3f, true);

        // Costado del estacionamiento: fila de árboles sobre el césped y arbustos.
        for (float z = -12f; z <= 48f; z += 7f)
            Arbol(v, new Vector3(-25f + Random.Range(-1f, 1f), 0f, z), Random.Range(0.85f, 1.3f));
        for (float z = -10f; z <= 36f; z += 5f) Arbusto(v, new Vector3(-23f, 0f, z));

        // Fondo: fila de árboles detrás del edificio.
        for (float x = -16f; x <= 30f; x += 6.5f)
            Arbol(v, new Vector3(x, 0f, -20f + Random.Range(-1f, 1f)), Random.Range(0.8f, 1.2f));

        // Plaza: jardineras con arbustos entre las bancas.
        foreach (float z in new[] { 0f, 30f })
        {
            Caja("Jardinera", v, new Vector3(19f, 0f, z - 0.6f), new Vector3(23f, 0.45f, z + 0.6f), "Concreto");
            for (int i = 0; i < 3; i++) Arbusto(v, new Vector3(19.7f + i * 1.3f, 0.45f, z));
        }
    }

    static void Arbusto(Transform padre, Vector3 pos)
    {
        GameObject a = Primitiva(PrimitiveType.Sphere, "Arbusto", padre, Random.value > 0.5f ? "Copa" : "Copa2");
        Object.DestroyImmediate(a.GetComponent<Collider>());
        a.transform.position = pos + Vector3.up * 0.45f;
        a.transform.localScale = new Vector3(1.2f, 0.9f, 1.2f);
    }

    static void Palmera(Transform padre, Vector3 pos)
    {
        Transform p = Grupo("Palmera", padre);
        GameObject tronco = Primitiva(PrimitiveType.Cylinder, "Tronco", p, "Tronco");
        tronco.transform.position = pos + Vector3.up * 3f;
        tronco.transform.localScale = new Vector3(0.3f, 3f, 0.3f);
        for (int i = 0; i < 7; i++)
        {
            GameObject hoja = Primitiva(PrimitiveType.Cube, "Hoja", p, "Copa2");
            Object.DestroyImmediate(hoja.GetComponent<Collider>());
            hoja.transform.position = pos + Vector3.up * 6f;
            hoja.transform.rotation = Quaternion.Euler(25f, i * 360f / 7f, 0f);
            hoja.transform.position += hoja.transform.forward * 1.3f;
            hoja.transform.localScale = new Vector3(0.5f, 0.05f, 2.8f);
        }
    }

    static void Arbol(Transform padre, Vector3 pos) { Arbol(padre, pos, 1f); }

    static void Arbol(Transform padre, Vector3 pos, float escala)
    {
        Transform a = Grupo("Arbol", padre);
        GameObject tronco = Primitiva(PrimitiveType.Cylinder, "Tronco", a, "Tronco");
        tronco.transform.position = pos + new Vector3(0f, 1.5f * escala, 0f);
        tronco.transform.localScale = new Vector3(0.35f, 1.5f * escala, 0.35f);
        // Copa hecha de varias esferas para que no se vea como una sola bola.
        Vector3[] partes = { new Vector3(0f, 4.2f, 0f), new Vector3(1.1f, 3.8f, 0.4f), new Vector3(-1f, 3.9f, -0.5f), new Vector3(0.2f, 4.9f, -0.3f) };
        for (int i = 0; i < partes.Length; i++)
        {
            GameObject copa = Primitiva(PrimitiveType.Sphere, "Copa", a, i % 2 == 0 ? "Copa" : "Copa2");
            Object.DestroyImmediate(copa.GetComponent<Collider>());
            copa.transform.position = pos + partes[i] * escala;
            copa.transform.localScale = new Vector3(3.2f, 2.4f, 3.2f) * escala;
        }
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

    // Letrero: placa azul con letras blancas (rotY = 0: se lee mirando hacia +Z; 90: mirando hacia +X).
    static void Cartel(Transform padre, string texto, Vector3 pos, float rotY, bool crear = true, float letra = 1.5f)
    {
        if (!crear) return;
        GameObject g = new GameObject("Cartel_" + texto);
        g.transform.SetParent(padre, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
        AplicarCapa(g);
        float ancho = 0.25f + texto.Length * letra * 0.075f;
        GameObject placa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        placa.name = "Placa";
        Object.DestroyImmediate(placa.GetComponent<Collider>());
        placa.transform.SetParent(g.transform, false);
        placa.transform.localPosition = new Vector3(0f, 0f, 0.03f);
        placa.transform.localScale = new Vector3(ancho, letra * 0.26f, 0.03f);
        placa.GetComponent<MeshRenderer>().sharedMaterial = materiales["Letrero"];
        var t = g.AddComponent<TMPro.TextMeshPro>();
        t.text = texto;
        t.fontSize = letra;
        t.fontStyle = TMPro.FontStyles.Bold;
        t.color = Color.white;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.rectTransform.sizeDelta = new Vector2(ancho, letra * 0.22f);
    }

    // Placa con el número del aula junto a la puerta.
    static void PlacaAula(Transform padre, int lado, float zPuerta, float y, string numero)
    {
        Cartel(padre, numero, new Vector3(lado * 1.3f, y + 2.3f, zPuerta - 0.55f), lado < 0 ? -90f : 90f, true, 1.1f);
    }

    // Diario mural en el pasillo (como los de las fotos).
    static void DiarioMural(Transform padre, int lado, float z, float y)
    {
        float x = lado * 1.39f;
        Caja("DiarioMural", padre, new Vector3(x - 0.02f, y + 1.1f, z - 0.45f), new Vector3(x + 0.02f, y + 2.1f, z + 0.45f), "Letrero", false);
        Caja("Hoja", padre, new Vector3(x - 0.03f * lado - 0.01f, y + 1.2f, z - 0.35f), new Vector3(x - 0.03f * lado + 0.01f, y + 1.65f, z - 0.02f), "Blanco", false);
        Caja("Hoja", padre, new Vector3(x - 0.03f * lado - 0.01f, y + 1.5f, z + 0.05f), new Vector3(x - 0.03f * lado + 0.01f, y + 1.95f, z + 0.35f), "Blanco", false);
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
            if (hu.desde > cursor) ParedZ(muro, x, h, y, alto, cursor, hu.desde, mat);
            if (hu.antepecho > 0f)
            {
                Caja("Antepecho", muro, new Vector3(x - h, y, hu.desde), new Vector3(x + h, y + hu.antepecho, hu.hasta), mat);
                Caja("Vidrio", muro, new Vector3(x - 0.02f, y + hu.antepecho, hu.desde), new Vector3(x + 0.02f, y + hu.alto, hu.hasta), "Vidrio");
            }
            if (hu.alto < alto) Caja("Dintel", muro, new Vector3(x - h, y + hu.alto, hu.desde), new Vector3(x + h, y + alto, hu.hasta), mat);
            cursor = hu.hasta;
        }
        if (zB > cursor) ParedZ(muro, x, h, y, alto, cursor, zB, mat);
    }

    static void ParedZ(Transform muro, float x, float h, float y, float alto, float z0, float z1, string mat)
    {
        Caja("Tramo", muro, new Vector3(x - h, y, z0), new Vector3(x + h, y + alto, z1), mat);
        if (mat == "Pared" && y < Niveles * AltoPiso - 1f)
            Caja("Zocalo", muro, new Vector3(x - h - 0.015f, y, z0), new Vector3(x + h + 0.015f, y + 0.1f, z1), "Zocalo", false);
    }

    static void ParedX(Transform muro, float z, float h, float y, float alto, float x0, float x1, string mat)
    {
        Caja("Tramo", muro, new Vector3(x0, y, z - h), new Vector3(x1, y + alto, z + h), mat);
        if (mat == "Pared")
            Caja("Zocalo", muro, new Vector3(x0, y, z - h - 0.015f), new Vector3(x1, y + 0.1f, z + h + 0.015f), "Zocalo", false);
    }

    static void MuroX(string nombre, Transform padre, float z, float xA, float xB, float y, float alto, string mat, params Hueco[] huecos)
    {
        Transform muro = Grupo(nombre, padre);
        float h = Muro / 2f;
        float cursor = xA;
        foreach (Hueco hu in huecos)
        {
            if (hu.desde > cursor) ParedX(muro, z, h, y, alto, cursor, hu.desde, mat);
            if (hu.alto < alto) Caja("Dintel", muro, new Vector3(hu.desde, y + hu.alto, z - h), new Vector3(hu.hasta, y + alto, z + h), mat);
            cursor = hu.hasta;
        }
        if (xB > cursor) ParedX(muro, z, h, y, alto, cursor, xB, mat);
    }

    static GameObject Caja(string nombre, Transform padre, Vector3 min, Vector3 max, string mat, bool colision = true)
    {
        GameObject caja = GameObject.CreatePrimitive(PrimitiveType.Cube);
        caja.name = nombre;
        caja.transform.SetParent(padre, false);
        caja.transform.position = (min + max) / 2f;
        caja.transform.localScale = max - min;
        Vector3 tam = max - min;
        caja.GetComponent<MeshRenderer>().sharedMaterial =
            mat == "Ceramica" && texAzulejo != null ? Repetido("Azulejo", texAzulejo, "Ceramica", tam.x, tam.z, 0.6f) :
            mat == "Ladrillo" && texLadrillo != null ? Repetido("Ladrillo", texLadrillo, "Ladrillo", tam.x, tam.z, 1.2f) :
            materiales[mat];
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
        Material(carpeta, "Zocalo", "#6E7378", 0.3f);
        Material(carpeta, "Pulsador", "#D41C1C", 0.4f);
        Material pantalla = Material(carpeta, "Pantalla", "#2A5DA8", 0.8f);
        pantalla.EnableKeyword("_EMISSION");
        pantalla.SetColor("_EmissionColor", new Color(0.15f, 0.35f, 0.7f));
        Material(carpeta, "Copa2", "#52923A", 0.05f);
        Material letrero = Material(carpeta, "Letrero", "#1F5FAF", 0.5f);
        letrero.EnableKeyword("_EMISSION");
        letrero.SetColor("_EmissionColor", new Color(0.05f, 0.18f, 0.45f));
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

    // Azulejos y ladrillos: texturas generadas por código (una baldosa por textura) y guardadas como PNG.
    static void CrearTexturas()
    {
        texAzulejo = Textura("Assets/Texturas/Azulejo.png", (x, y) =>
        {
            bool junta = x < 5 || y < 5;
            float ruido = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.05f;
            return junta ? new Color(0.48f, 0.5f, 0.52f) : new Color(0.68f + ruido, 0.7f + ruido, 0.72f + ruido);
        });
        texLadrillo = Textura("Assets/Texturas/Ladrillo.png", (x, y) =>
        {
            int fila = y / 32;
            int desplaz = (fila % 2) * 32;
            bool junta = y % 32 < 3 || (x + desplaz) % 64 < 3;
            float ruido = Mathf.PerlinNoise(x * 0.1f, y * 0.1f) * 0.1f;
            return junta ? new Color(0.62f, 0.58f, 0.52f) : new Color(0.64f + ruido, 0.32f + ruido * 0.5f, 0.24f);
        });
    }

    static Texture2D Textura(string ruta, System.Func<int, int, Color> pintar)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Texturas")) AssetDatabase.CreateFolder("Assets", "Texturas");
        if (!System.IO.File.Exists(ruta))
        {
            var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                    tex.SetPixel(x, y, pintar(x, y));
            System.IO.File.WriteAllBytes(ruta, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ruta);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // Un material por tamaño de losa, para que las baldosas tengan siempre el mismo tamaño real.
    static Material Repetido(string nombre, Texture2D tex, string baseMat, float ancho, float largo, float baldosa)
    {
        int rx = Mathf.Max(1, Mathf.RoundToInt(ancho / baldosa));
        int rz = Mathf.Max(1, Mathf.RoundToInt(largo / baldosa));
        string clave = $"{nombre}_{rx}x{rz}";
        if (materiales.TryGetValue(clave, out Material m)) return m;
        const string carpeta = "Assets/Materiales/FICCT/Repetidos";
        if (!AssetDatabase.IsValidFolder(carpeta)) AssetDatabase.CreateFolder("Assets/Materiales/FICCT", "Repetidos");
        string ruta = $"{carpeta}/Mat_{clave}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(materiales[baseMat]);
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", new Vector2(rx, rz));
        EditorUtility.SetDirty(m);
        materiales[clave] = m;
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
