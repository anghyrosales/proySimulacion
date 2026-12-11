using UnityEngine;

// Punto de encuentro en el patio: cuando el jugador entra durante la emergencia, termina con éxito.
public class ZonaSegura : MonoBehaviour
{
    void OnTriggerEnter(Collider otro)
    {
        if (otro.GetComponent<ControladorPrimeraPersona>() != null)
            GestorSimulacion.Instancia.LlegarPuntoEncuentro();
    }
}
