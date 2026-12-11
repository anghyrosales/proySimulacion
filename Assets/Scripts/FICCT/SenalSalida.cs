using TMPro;
using UnityEngine;

// Señal de salida con el material del Shader Graph SG_Senal.
// Tres estados: Normal (verde fijo), Emergencia (verde parpadeando) y Bloqueada (roja parpadeando).
public class SenalSalida : MonoBehaviour
{
    public enum EstadoSenal { Normal, Emergencia, Bloqueada }

    [SerializeField] Renderer panel;
    [SerializeField] TMP_Text texto;
    [SerializeField] string textoSalida = "SALIDA";
    [SerializeField] bool seBloquea;   // true en las señales de la escalera principal

    static readonly int idColor = Shader.PropertyToID("_ColorBase");
    static readonly int idPulso = Shader.PropertyToID("_Pulso");
    static readonly Color verde = new Color(0.1f, 0.75f, 0.3f);
    static readonly Color rojo = new Color(0.9f, 0.1f, 0.1f);

    MaterialPropertyBlock bloque;

    void Awake()
    {
        bloque = new MaterialPropertyBlock();
        Aplicar(EstadoSenal.Normal);
    }

    public void MostrarEmergencia() { Aplicar(EstadoSenal.Emergencia); }
    public void MostrarBloqueo() { if (seBloquea) Aplicar(EstadoSenal.Bloqueada); }

    public void Aplicar(EstadoSenal estado)
    {
        if (bloque == null) bloque = new MaterialPropertyBlock();
        panel.GetPropertyBlock(bloque);
        bloque.SetColor(idColor, estado == EstadoSenal.Bloqueada ? rojo : verde);
        bloque.SetFloat(idPulso, estado == EstadoSenal.Normal ? 0f : 1f);
        panel.SetPropertyBlock(bloque);
        if (texto != null) texto.text = estado == EstadoSenal.Bloqueada ? "SALIDA BLOQUEADA" : textoSalida;
    }

    public void Configurar(Renderer r, TMP_Text t, string txt, bool bloquea)
    {
        panel = r; texto = t; textoSalida = txt; seBloquea = bloquea;
    }
}
