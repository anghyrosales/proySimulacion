using UnityEngine;

// Extintor dentro de su gabinete de vidrio: con E el jugador rompe el vidrio y lo toma.
public class Extintor : Interactuable
{
    [SerializeField] GameObject modelo;   // el extintor que se ve dentro de la caja
    [SerializeField] GameObject vidrio;

    bool tomado;

    public override bool PuedeInteractuar => !tomado;
    public override string TextoIndicacion => "E: Romper el vidrio y tomar el extintor";

    public override void Interactuar()
    {
        if (tomado) return;
        LanzadorExtintor lanzador = FindAnyObjectByType<LanzadorExtintor>();
        if (lanzador == null) return;
        tomado = true;
        lanzador.Equipar();
        if (modelo != null) modelo.SetActive(false);
        if (vidrio != null) vidrio.SetActive(false);
        foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
    }

    public void Configurar(GameObject m, GameObject v) { modelo = m; vidrio = v; }
}
