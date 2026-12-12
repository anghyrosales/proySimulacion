using UnityEngine;

// Inhalador / respirador en un soporte de pared: con E el jugador lo usa y recupera algo de vida.
// Sirve para aguantar más tiempo caminando entre el humo.
public class Inhalador : Interactuable
{
    [SerializeField] float vidaQueDevuelve = 30f;
    [SerializeField] GameObject modelo;   // lo que desaparece al usarlo

    bool usado;

    public override bool PuedeInteractuar => !usado;
    public override string TextoIndicacion => $"E: Usar inhalador (+{vidaQueDevuelve:0}% de vida)";

    public override void Interactuar()
    {
        if (usado) return;
        SaludJugador salud = FindAnyObjectByType<SaludJugador>();
        if (salud == null) return;
        usado = true;
        salud.Curar(vidaQueDevuelve);
        if (modelo != null) modelo.SetActive(false);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (GestorSimulacion.Instancia != null)
            GestorSimulacion.Instancia.Avisar($"Usaste un inhalador: +{vidaQueDevuelve:0}% de vida.", 2.5f);
    }

    public void Configurar(GameObject m) { modelo = m; }
}
