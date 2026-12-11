using UnityEngine;

// Extintor colgado en la pared: con E el jugador lo recoge.
public class Extintor : Interactuable
{
    public override string TextoIndicacion => "E: Tomar extintor";

    public override void Interactuar()
    {
        LanzadorExtintor lanzador = FindAnyObjectByType<LanzadorExtintor>();
        if (lanzador == null) return;
        lanzador.Equipar();
        gameObject.SetActive(false);
    }
}
