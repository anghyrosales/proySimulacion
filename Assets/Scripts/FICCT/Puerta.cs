using UnityEngine;

// Puerta que gira sobre su bisagra (este objeto). La hoja es un hijo con collider
// y NavMeshObstacle con carve: cerrada corta el NavMesh, abierta lo libera.
public class Puerta : Interactuable
{
    [SerializeField] bool bloqueada = false;
    [SerializeField] float anguloAbierta = 95f;
    [SerializeField] float velocidad = 180f;   // grados por segundo

    Quaternion rotacionCerrada;
    bool abierta;

    public bool Abierta => abierta;
    public override bool PuedeInteractuar => !bloqueada;
    public override string TextoIndicacion => abierta ? "E: Cerrar puerta" : "E: Abrir puerta";

    void Awake()
    {
        rotacionCerrada = transform.localRotation;
    }

    public override void Interactuar()
    {
        abierta = !abierta;
    }

    public void Abrir() { abierta = true; }
    public void Cerrar() { abierta = false; }
    public void Desbloquear() { bloqueada = false; }

    void Update()
    {
        Quaternion destino = abierta ? rotacionCerrada * Quaternion.Euler(0f, anguloAbierta, 0f) : rotacionCerrada;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, destino, velocidad * Time.deltaTime);
    }
}
