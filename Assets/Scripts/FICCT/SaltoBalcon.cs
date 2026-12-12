using UnityEngine;

// Baranda del balcón del piso 1: durante la emergencia el jugador puede saltar con E.
// La caída quita el 50% de la vida; si tiene 50% o menos, no sobrevive y el simulacro falla.
public class SaltoBalcon : Interactuable
{
    [SerializeField] float danoCaida = 50f;
    [SerializeField] float zAterrizaje = 40.7f;   // justo afuera de la baranda

    public override bool PuedeInteractuar =>
        GestorSimulacion.Instancia != null && GestorSimulacion.Instancia.EnEmergencia;

    public override string TextoIndicacion => $"E: Saltar por el balcón (pierdes {danoCaida:0}% de vida)";
    public override string MotivoBloqueo => "Solo en una emergencia";

    public override void Interactuar()
    {
        if (!PuedeInteractuar) return;
        SaludJugador salud = FindAnyObjectByType<SaludJugador>();
        if (salud == null) return;

        // Pasa por encima de la baranda y cae por gravedad.
        CharacterController cc = salud.GetComponent<CharacterController>();
        Vector3 p = salud.transform.position;
        if (cc != null) cc.enabled = false;
        salud.transform.position = new Vector3(Mathf.Clamp(p.x, -9f, 9f), p.y + 0.3f, zAterrizaje);
        if (cc != null) cc.enabled = true;

        if (salud.Vida <= danoCaida)
        {
            salud.Perder("Saltaste del balcón con poca vida y no sobreviviste a la caída.");
            return;
        }
        salud.RecibirDano(danoCaida);
        GestorSimulacion.Instancia.Avisar($"¡Saltaste del balcón! Perdiste {danoCaida:0}% de vida.\nCorre al punto de encuentro en el patio.", 4f);
    }
}
