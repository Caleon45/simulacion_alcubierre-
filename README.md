# Simulador de Propulsión Espacial y Métrica de Alcubierre

Proyecto desarrollado en **Unity 6 (`6000.3.24f1`)** con **5 simulaciones físicas integradas** (100% física analítica y cinemática propia, **sin dependencias de `RigidBody`**).

## Estructura del Repositorio

- **`Ejecutable_Win64/`** — Ejecutable compilado para Windows 64-bit (`SimuladorAlcubierre.exe`).
- **`Analisis_Matematico_y_Fisico_Simulador_Alcubierre.docx` / `.pdf`** — Documentación científica estructurada en **Modelo Conceptual, Modelo Matemático y Modelo de Variables**.
- **`Presentacion/`** — Presentación web interactiva (`index.html`, 13 diapositivas con visor 3D y 5 laboratorios matemáticos animados en vivo).
- **`Assets/`**, **`Packages/`**, **`ProjectSettings/`** — Código fuente C#, shaders propios (`ProceduralPlanet`, `BlackHoleAccretion`) y configuración de Unity.
- **`contexto/`** — Referencias teóricas base del proyecto.

## Ejecución Rápida

1. **Simulador (.exe):** descarga el repositorio y ejecuta `Ejecutable_Win64/SimuladorAlcubierre.exe`.
2. **Presentación:** abre `Presentacion/index.html` en cualquier navegador (funciona sin conexión).
3. **Documentación Matemática:** abre `Analisis_Matematico_y_Fisico_Simulador_Alcubierre.pdf` o `.docx` desde la raíz.

## Controles (Teclado/Ratón y Mando Xbox / PlayStation)

- **Movimiento interior / EVA:** `WASD` o **Stick Izquierdo** (`RB`/`LB` para subir/bajar en EVA).
- **Cámara libre 3D:** arrastrar clic derecho o **Stick Derecho**.
- **Puntero virtual en mando ("puntico"):** gatillo **`LT` / `L2`** para activar o desactivar; **`A`/`✕` o `RT`/`R2`** para clic.
- **Accesos:** `F` o `Y`/`△` (salir/entrar nave) · `V` o `X`/`□` (Cabina 3D ↔ Mapa 2D) · `P` (Piloto Automático) · `Espacio` (Pausa) · `R` (Reiniciar en Tierra).
