using UnityEngine;

// En un momento de la emergencia se derrumba parte de la escalera principal.
// Los escombros tienen NavMeshObstacle con carve: las personas recalculan su ruta
// hacia la escalera de emergencia.
public class RutaBloqueada : MonoBehaviour
{
    [SerializeField] GameObject[] escombros;
    [SerializeField] AudioSource sonido;

    void Awake()
    {
        foreach (GameObject e in escombros) e.SetActive(false);
    }

    public void Bloquear()
    {
        foreach (GameObject e in escombros) e.SetActive(true);
        if (sonido != null) sonido.Play();
        foreach (SenalSalida s in FindObjectsByType<SenalSalida>()) s.MostrarBloqueo();
        Debug.Log("Ruta bloqueada: derrumbe en la escalera principal.");
    }

    public void Configurar(GameObject[] e) { escombros = e; }
}
