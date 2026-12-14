# Simulacro de incendio en la FICCT (Unity 6)

Segundo parcial de Programación Gráfica. Simulacro de incendio jugable en primera persona dentro del
edificio de la FICCT: el jugador debe activar la alarma, rescatar a las personas atrapadas y llegar al
punto de encuentro en el patio antes de que el fuego y el humo lo impidan.

**Video de Demostración:**
https://github.com/anghyrosales/proySimulacion/releases/tag/v1.1

- **Motor:** Unity 6 (6000.6), Universal Render Pipeline
- **Escena principal:** `Assets/Scenes/Escenario.unity`
- **Ejecutable:** carpeta `Build/` (Windows, `SimulacroFICCT.exe`). Se comparte la carpeta completa.

## Controles

| Tecla | Acción |
|---|---|
| W A S D | Caminar |
| Shift | Correr |
| C o Ctrl | Agacharse (bajo el humo se pierde mucha menos vida) |
| Ratón | Mirar |
| E | Usar: pulsador, extintor, puertas, ayudar a personas |
| Clic izquierdo (mantener) | Usar el extintor |
| M | Agrandar / achicar el mapa |
| Enter | Empezar el simulacro |
| R | Reiniciar (en la pantalla de resultados) |
| Esc | Salir del ejecutable |

## Cómo se juega

1. Empiezas en el **piso 4**, en horario de clases. Las personas caminan por los pasillos y entran y salen de las aulas.
2. A los pocos segundos empieza un **incendio en un aula del piso 4**, que va bajando piso por piso.
3. Busca el **pulsador de alarma** (pared del pasillo del piso 4, marcado con una **flecha roja flotante**). Los extintores tienen una **flecha amarilla** y las personas que hay que rescatar una **flecha naranja**. Si no lo activas, la alarma suena sola más tarde y la misión no cuenta.
4. Con la alarma, las personas evacúan, se cortan las luces normales y quedan las de emergencia, y se abren las puertas de la escalera de emergencia.
5. El fuego se propaga y el humo baja del techo. **Agáchate** para respirar mejor.
6. A los 45 s de emergencia **se derrumba la escalera principal** (8 segundos antes aparece un aviso): hay que usar la **escalera de emergencia** (al fondo del pasillo, entre los baños).
7. En pantalla siempre ves **en qué piso estás** y un **mapa** del piso con los ascensores, la escalera y la salida de emergencia. Cuando hay una persona que necesita ayuda cerca, aparece un **aviso con la distancia**.
   Rescata a las **3 personas heridas** (naranja) y guía a la **persona desorientada** (amarilla) con **E**: te siguen hasta el patio.
8. Llega al **punto de encuentro** (zona verde en la plaza, al costado del edificio del lado de la escalera). La pantalla final muestra el resultado.

## Misiones

| Misión | Cómo se cumple |
|---|---|
| Activar el pulsador de alarma | Usar el pulsador con E antes de que la alarma suene sola |
| Rescatar personas atrapadas (3) | Piso 2: baño de mujeres · Piso 3: aula izquierda 2 · Piso 4: laboratorio |
| Guiar a la persona desorientada | Auditorio del piso 4: se queda quieta al sonar la alarma hasta que la guías |
| Apagar un fuego pequeño (opcional) | Recoger un extintor y apagar un fuego pequeño |
| Llegar al punto de encuentro | Entrar en la zona verde de la plaza durante la emergencia |

**Éxito:** llegar al punto de encuentro. **Fracaso:** quedarse sin vida (fuego o humo) o que se acabe el tiempo (5 min).
La pantalla de resultados muestra el tiempo de evacuación, las personas rescatadas, las personas en el punto de
encuentro, los fuegos apagados, las misiones cumplidas y si fue éxito o fracaso. Con **R** se reinicia.

## Dónde está implementado cada requerimiento

### 1. Ambiente de la FICCT
| Requisito | Implementación |
|---|---|
| Edificio de 4 pisos + planta baja | `Assets/Editor/GeneradorFICCT.cs` (menú **FICCT > Generar edificio**) crea el objeto `FICCT` |
| Varias aulas | 4 aulas por lado del pasillo en cada piso (`FICCT/Piso_N/Muros`) |
| Laboratorio | Piso 4, junto al baño de hombres, con mesas y computadoras (`FICCT/Piso_4/Laboratorio`) |
| Escalera | Escalera interior en U (`FICCT/EscaleraInterior`) y escalera de emergencia exterior (`FICCT/EscaleraEmergencia`) |
| Patio como punto de encuentro | Plaza con árboles y bancas al costado del edificio: `FICCT/Exterior/PuntoEncuentro` + trigger `Simulacro/ZonaSegura` (`ZonaSegura.cs`) |
| Dos salidas, una de emergencia | Escalera principal hasta la planta baja (salida por el frente o por el pasillo techado hacia la plaza); salida de emergencia al fondo de cada piso hacia la escalera exterior |
| Colisiones coherentes | Todo el edificio tiene colliders; límites invisibles `FICCT/Exterior/Limites` y `LimiteEscenario.cs` en el jugador |
| Otros detalles | Planta baja: hall de ascensores, Centro Interno, Sala de Docentes, biblioteca y pasillo techado. Pisos: baños, zona de mesas (pisos 1 y 2), balcón (piso 1), oficinas (pisos 2 y 3), auditorio y laboratorio (piso 4), ascensores con cartel "no usar en caso de incendio" |

### 2. Más personas en movimiento
| Requisito | Implementación |
|---|---|
| 20+ personas con NavMesh en distintas aulas y pisos | 24 personas en `Simulacro/Personas` (5 por piso + especiales), script `Assets/Scripts/FICCT/PersonaFICCT.cs` |
| Actividad propia antes de la alarma | Estado `Rutina`: caminan entre el pasillo, las aulas, los baños y el laboratorio |
| Evacúan al sonar la alarma | `Evacuar()` conectado al evento `alIniciarEmergencia` de `GestorSimulacion` |
| Distinta velocidad y ruta | Velocidad aleatoria por persona; la mitad prefiere la escalera principal y la otra mitad la de emergencia |
| Persona desorientada | `Persona_Desorientada_P4`: se queda quieta hasta que el jugador la guía con E |

### 3. Misiones extra
| Requisito | Implementación |
|---|---|
| Salvar 3 personas atrapadas o heridas (E y te siguen) | `PersonaFICCT` tipo `Atrapada` (hereda de `Interactuable`); al llegar al patio llama a `GestorSimulacion.RegistrarRescate` |
| Misión extra: pulsador de alarma | `PulsadorAlarma.cs` → `GestorSimulacion.ActivarAlarma(true)` |
| Pantalla de resultados con reinicio | `GestorSimulacion.Terminar()` arma el panel; R recarga la escena |

### 4. Nuevas implementaciones
| Requisito | Implementación |
|---|---|
| **4.1 Extintor** (raycast + partículas; grandes no se apagan) | `Extintor.cs` (recoger con E), `LanzadorExtintor.cs` (SphereCast desde la cámara + `ParticleSystem` del chorro), `FocoFuego.RecibirExtintor()` ignora los fuegos grandes |
| **4.2 Propagación del fuego y del humo** | `GestorIncendio.cs`: corrutina que enciende nuevos focos por etapas, empezando en el piso 4 y bajando; `FocoFuego.cs` crece con el tiempo; `ZonaHumo.cs`: capa de humo que baja del techo |
| De pie vs agachado | `ZonaHumo` compara la altura de la cámara con el borde del humo; `SaludJugador.RespirarHumo()`; agacharse en `ControladorPrimeraPersona.cs` |
| **4.3 Ruta bloqueada** (NavMeshObstacle con carve) | `RutaBloqueada.cs`: derrumbe en la escalera principal a los 45 s (`Simulacro/Derrumbe_EscaleraPrincipal`, NavMeshObstacle con carve); los fuegos grandes también tienen obstáculo con carve. `PersonaFICCT` vuelve a pedir la ruta cada 0,5 s y cambia a la escalera de emergencia |
| **4.4 Señalización con Shader Graph** (normal, emergencia, bloqueada) | `Assets/Materiales/SG_Senal.shadergraph` + `SenalSalida.cs`: verde fijo (normal), verde parpadeando (emergencia), rojo parpadeando "SALIDA BLOQUEADA" |
| Corte de luces normales | `ControlIluminacion.cs`: apaga las luces normales y los tubos del techo y deja solo las luces rojas de emergencia |

## Extras de navegación y ambientación

| Extra | Implementación |
|---|---|
| Indicador de piso, aviso de personas cercanas y mapa | `NavegacionHUD.cs` + cámara cenital ortográfica `CamaraMapa` (capa `Mapa` para las etiquetas y la flecha del jugador) |
| Azulejos y ladrillos | Texturas generadas por código (`Assets/Texturas/Azulejo.png`, `Ladrillo.png`) con repetición según el tamaño de cada losa |
| Letreros, placas de aulas, diarios murales, gabinetes contra incendios, zócalos | `GeneradorFICCT.cs` |
| Árboles, palmeras, arbustos, jardineras, farolas y autos | `GeneradorFICCT.cs` (`Vegetacion`, `Auto`) |

## Estructura

```
Assets/
  Editor/GeneradorFICCT.cs        Genera el edificio (FICCT > Generar edificio)
  Editor/ConfigurarSimulacro.cs   Arma el simulacro en la escena (FICCT > Configurar simulacro)
  Scripts/FICCT/                  Lógica del simulacro (gestor, personas, fuego, humo, extintor, señales...)
  Scripts/Emergencia/             Scripts de la clase (fuego, salud del jugador, luces, humo ambiente)
  Scripts/ControladorPrimeraPersona.cs
  Materiales/SG_Senal.shadergraph Shader de las señales
  Scenes/Escenario.unity
```

## Créditos

Base del proyecto hecha en clase y tutorial "Unity 6 desde cero: un simulador de evacuación"
(repositorio `kenjikv/simulador-evacuacion-unity`), del que se reutilizan la interfaz de interacción y el Shader Graph de las señales.

### Ayudas del extintor
- Con el extintor en mano aparece una **línea de alcance** con un aro al final: muestra hasta dónde llega el chorro (5 m). Se pone **verde** si apuntas a un fuego que se puede apagar, **roja** si es un fuego grande y celeste si no hay fuego al alcance.
- Los fuegos pequeños (los que sí se apagan) **parpadean** y muestran un **aro verde** en el piso mientras tienes el extintor.

### Personas
- Tienen piernas, brazos (se balancean al caminar), cabeza con pelo y ojos, y los estudiantes llevan mochila. Miden ≈1,4 m y el jugador puede **atravesarlas**, así no bloquean puertas ni pasillos cuando te siguen.

### Novedades de la última versión
- **Extintores en gabinetes de vidrio** (E: romper el vidrio y tomarlo). El modelo tiene cuerpo, etiqueta, válvula, manómetro, manija, pasador y manguera. **Después de apagar un fuego el extintor queda vacío** y desaparece de la mano.
- **Alarma intermitente**: las luces normales siguen cortadas y las de emergencia alternan entre rojo y blanco; la pantalla se tiñe de rojo solo en la fase roja.
- El velo rojo por perder vida es más suave. La **barra de vida muestra el porcentaje** y la vida baja más lento (humo: 1,5/s de pie y 0,2/s agachado; fuego: 16/s pequeño y 30/s grande).
- **Puertas cerradas** en algunas aulas (incluidas las de dos personas heridas) y en las oficinas de los pisos 2 y 3: se abren y cierran con **E**.
- **Misiones** sobre un cuadro negro transparente; las cumplidas se marcan con [x] y en **verde**. **Tab** pliega o despliega el cuadro.
- **Inhaladores** en botiquines de pared (uno por piso, flecha verde): con E devuelven **30% de vida**.
- **Salto por el balcón** (piso 1, baranda del frente, solo en la emergencia): con E saltas y pierdes **50% de vida**; si tienes 50% o menos, no sobrevives y el simulacro falla.

