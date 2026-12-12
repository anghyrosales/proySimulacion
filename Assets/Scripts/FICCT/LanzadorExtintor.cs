using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Va en el jugador. Cuando tiene un extintor, con clic izquierdo lanza un chorro:
// un raycast hacia adelante que apaga los fuegos pequeños que toca, y partículas para verlo.
public class LanzadorExtintor : MonoBehaviour
{
    [SerializeField] Camera camara;
    [SerializeField] ParticleSystem chorro;
    [SerializeField] GameObject modeloEnMano;
    [SerializeField] TMP_Text textoCarga;
    [SerializeField] float alcance = 5f;
    [SerializeField] float cargaSegundos = 12f;

    bool tieneExtintor;
    float carga;

    public void Equipar()
    {
        tieneExtintor = true;
        carga = cargaSegundos;
        if (modeloEnMano != null) modeloEnMano.SetActive(true);
        ActualizarTexto();
        GestorSimulacion.Instancia.Avisar("Tienes un extintor: mantén clic izquierdo para usarlo.\nLos fuegos grandes no se pueden apagar.", 4f);
    }

    // En Awake (no en Start): el gestor apaga este componente al iniciar y Start no llegaría a correr.
    void Awake()
    {
        if (modeloEnMano != null) modeloEnMano.SetActive(false);
        if (textoCarga != null) textoCarga.enabled = false;
    }

    void OnDisable()
    {
        if (chorro != null) chorro.Stop();
    }

    void Update()
    {
        bool usando = tieneExtintor && carga > 0f && Mouse.current.leftButton.isPressed;

        if (usando && !chorro.isEmitting) chorro.Play();
        if (!usando && chorro.isEmitting) chorro.Stop();
        if (!usando) return;

        carga -= Time.deltaTime;
        ActualizarTexto();

        // QueryTriggerInteraction.Collide: los fuegos son triggers.
        Ray rayo = new Ray(camara.transform.position, camara.transform.forward);
        RaycastHit[] golpes = Physics.SphereCastAll(rayo, 0.4f, alcance, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit g in golpes)
        {
            FocoFuego fuego = g.collider.GetComponentInParent<FocoFuego>();
            if (fuego != null) fuego.RecibirExtintor(Time.deltaTime);
        }

        if (carga <= 0f)
        {
            GestorSimulacion.Instancia.Avisar("El extintor se vació.", 2.5f);
            if (modeloEnMano != null) modeloEnMano.SetActive(false);
            tieneExtintor = false;
        }
    }

    void ActualizarTexto()
    {
        if (textoCarga == null) return;
        textoCarga.enabled = tieneExtintor;
        textoCarga.text = $"Extintor: {Mathf.CeilToInt(carga / cargaSegundos * 100f)}%";
    }
}
