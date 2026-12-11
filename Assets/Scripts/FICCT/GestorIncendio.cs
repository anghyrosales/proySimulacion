using System.Collections;
using UnityEngine;

// Propagación: enciende el primer foco y, con una corrutina, va encendiendo los siguientes
// cada cierto tiempo. Con cada foco también se activa su zona de humo.
public class GestorIncendio : MonoBehaviour
{
    [System.Serializable]
    public class Etapa
    {
        public float segundosDespues = 15f;   // espera desde la etapa anterior
        public FocoFuego[] focos;
        public ZonaHumo[] humos;
    }

    [SerializeField] Etapa[] etapas;

    bool iniciado;

    // La llama el evento "Al Iniciar Incendio" del gestor.
    public void Iniciar()
    {
        if (iniciado) return;
        iniciado = true;
        StartCoroutine(Propagar());
    }

    IEnumerator Propagar()
    {
        foreach (Etapa etapa in etapas)
        {
            yield return new WaitForSeconds(etapa.segundosDespues);
            foreach (FocoFuego f in etapa.focos) if (f != null) f.Encender();
            foreach (ZonaHumo h in etapa.humos) if (h != null) h.Activar();
            Debug.Log("El fuego se propagó a una zona nueva.");
        }
    }

    public void Configurar(Etapa[] e) { etapas = e; }
}
