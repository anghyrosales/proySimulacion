using UnityEngine;

// Pulsador de alarma contra incendios. Misión: activarlo antes de que la alarma suene sola.
public class PulsadorAlarma : Interactuable
{
    public override bool PuedeInteractuar =>
        GestorSimulacion.Instancia != null && GestorSimulacion.Instancia.Estado == EstadoSimulacion.Normal;

    public override string TextoIndicacion => "E: Activar alarma de incendio";
    public override string MotivoBloqueo => "La alarma ya está sonando";

    public override void Interactuar()
    {
        GestorSimulacion.Instancia.ActivarAlarma(true);
    }
}
