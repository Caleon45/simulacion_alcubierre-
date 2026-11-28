# Evaluación Matemática y Documentación Física del Simulador Espacial y Métrica de Alcubierre

Este documento presenta el resultado de la **auditoría matemática** realizada sobre el código fuente del simulador en Unity 6 (`Alcubierre.Scripts`) y explica de forma clara, lógica y directa qué ecuaciones físicas gobiernan cada módulo, cómo se conectan con la simulación visual 2D/3D y qué simplificaciones controladas se utilizan para mantener interactividad en tiempo real.

---

## 1. Resultado de la Auditoría Matemática

Tras revisar todas las constantes, unidades SI, signos y ecuaciones implementadas en [`SpaceCoordinates.cs`](Assets/Scripts/SpaceCoordinates.cs), [`CelestialBody.cs`](Assets/Scripts/CelestialBody.cs), [`PropulsionPhysics.cs`](Assets/Scripts/PropulsionPhysics.cs), [`SimulationManager.cs`](Assets/Scripts/SimulationManager.cs), [`ShipConstruction.cs`](Assets/Scripts/ShipConstruction.cs), [`CockpitExteriorView.cs`](Assets/Scripts/Cockpit/CockpitExteriorView.cs) y [`BlackHoleAccretion.shader`](Assets/Shaders/BlackHoleAccretion.shader):

- **Constantes fundamentales verificadas (SI):** $c = 299\,792\,458\text{ m/s}$, $G = 6.67430 \times 10^{-11}\text{ m}^3\text{kg}^{-1}\text{s}^{-2}$, $g_0 = 9.80665\text{ m/s}^2$, $1\text{ UA} = 149\,597\,870.7\text{ km}$, $1\text{ año luz} = 9.4607304725808 \times 10^{12}\text{ km}$, $q_e = 1.602176634 \times 10^{-19}\text{ C}$, $m_p = 1.67262192 \times 10^{-27}\text{ kg}$, $M_{\odot} = 1.98847 \times 10^{30}\text{ kg}$, $M_{\oplus} = 5.97219 \times 10^{24}\text{ kg}$, $M_{\text{Luna}} = 7.342 \times 10^{22}\text{ kg}$.
- **Inconsistencia menor detectada y corregida durante la auditoría:** Al interpolar la distancia al Sol (`distanceToSunAU`) para el diámetro angular del Sol, la Luna tenía registrado `realDistanceAU = 0.00257` (distancia Tierra–Luna y no Sol–Luna $\approx 1.0\text{ UA}$), lo que hacía ver el Sol más grande desde la Luna. Se corrigió en `SimulationManager.cs` para mantener la Luna a $1.0\text{ UA}$ del Sol.
- **Compilación verificada:** `dotnet build Alcubierre.Scripts.csproj` → **0 errores, 0 advertencias**.

---

## 2. Física Mecánica Tradicional y Gravitación Newtoniana

### 2.1 Gravedad Real basada en Masas ($M$)
Cada cuerpo celeste en `CelestialBody.cs` posee su masa astronómica real $M$ (kg) y radio físico $R$ (km). A partir de estos dos datos se derivan directamente:

- **Parámetro gravitacional estándar:** $\mu = G M$
- **Aceleración gravitacional local:**
  $$g(r) = \frac{G M}{r^2}$$
- **Velocidad orbital circular:**
  $$v_{\text{orb}} = \sqrt{\frac{G M}{r}}$$
- **Velocidad de escape:**
  $$v_{\text{esc}} = \sqrt{\frac{2 G M}{r}}$$

**Aplicación lógica en la simulación:** La gravedad gobierna el descenso y frenado de aterrizaje en cuerpos rocosos (Luna, Marte, Venus, Mercurio, Ceres), el peso inicial durante el despegue terrestre y la atracción gravitatoria que desvía la nave en el mapa 2D cuando pasa cerca de cuerpos masivos en modo manual.

### 2.2 Primera y Segunda Ley de Newton (Inercia en Vacío vs. Arrastre Atmosférico)
En `SimulationManager.Simulate()` y `PropulsionPhysics.cs`, la velocidad real de la nave $v(t)$ evoluciona integrando la aceleración neta:

$$a_{\text{neta}} = a_{\text{motor}} - a_{\text{drag}} - g_{\text{axial}}$$

- **En el vacío espacial ($\rho = 0$):** Si el piloto coloca el empuje en **`0%` (`0% Inercia`)**, $a_{\text{motor}} = 0$ y $a_{\text{drag}} = 0$. La nave **conserva su velocidad inercial constante**, la fuerza sentida cae a $0.00\text{ g}$ y no se consume propelente. Para frenar en el espacio es obligatorio aplicar **retroempuje negativo (`-100%` a `-1%`)**.
- **En atmósfera planetaria (Tierra $< 120\text{ km}$, Marte, Venus):** Se aplica densidad barométrica exponencial y fuerza de arrastre aerodinámico:
  $$\rho(h) = \rho_0 e^{-h / H}, \qquad a_{\text{drag}} = \frac{\frac{1}{2}\rho(h) v^2 C_D A}{m(t)}$$
  Por ello, si cortas motores en la atmósfera terrestre, la nave sí frena por resistencia del aire y gravedad.
- **Estado estacionario ($v = 0$):** Cuando la velocidad real es $0\text{ km/s}$, el flujo de estrellas y polvo cósmico se detiene por completo.

### 2.3 Energía Cinética, Energía Potencial y Momento Lineal
Calculados en tiempo real usando la masa instantánea variable $m(t) = m_{\text{seca}} + m_{\text{propelente}}(t)$ y mostrados en las pantallas 3D integradas (`CockpitDiegeticUI.cs`):

- **Energía cinética clásica:** $E_k = \frac{1}{2} m(t) v^2$
- **Energía potencial gravitacional:** $U_g = -\frac{G M_{\text{dom}} m(t)}{r}$
- **Momento lineal:** $p = \gamma(v)\, m(t)\, v$

---

## 3. Dinámica Orbital Kepleriana (Mapa 2D y Cielo 3D)

En `CelestialBody.cs`, el movimiento de los planetas alrededor del Sol y de la Luna alrededor de la Tierra obedece las **tres leyes de Kepler**:

1. **1ª Ley (Órbitas elípticas con foco en el Sol/Tierra):**
   $$b = a\sqrt{1 - e^2}, \qquad x = a(\cos E - e), \qquad y = b\sin E$$
   donde $a$ es el semieje mayor, $b$ el semieje menor y $e$ la excentricidad orbital de cada cuerpo (Mercurio, Marte y Plutón con elipses marcadamente excéntricas).
2. **2ª Ley (Conservación del momento angular / áreas iguales en tiempos iguales):**
   $$\dot{\theta}(E) = \omega \cdot \left(\frac{a}{r}\right)^2 = \frac{\omega}{(1 - e\cos E)^2}$$
   Los planetas aceleran al acercarse al perihelio y desaceleran en el afelio.
3. **3ª Ley (Derivación gravitacional del periodo orbital):**
   $$\omega = \sqrt{\frac{G (M_{\text{central}} + M)}{a^3}}, \qquad T = \frac{2\pi}{\omega}$$
   Con los valores implementados se obtienen los periodos reales ($T_{\oplus} \approx 365.256\text{ días}$, $T_{\text{Luna}} \approx 27.32\text{ días}$).

Además, en el mapa 2D, si el piloto desvía manualmente la nave, `SimulationManager.DrawView()` **reforma dinámicamente la curva de trayectoria** desde la posición desviada real hacia el destino.

---

## 4. Los Tres Paradigmas de Propulsión

### 4.1 Propulsión Química (Hydrolox LOX/LH2)
- **Principio físico:** Combustión química exotérmica ($I_{\text{sp}} = 452\text{ s}$, velocidad de escape $v_e \approx 4.434\text{ km/s}$).
- **Ecuación del cohete de Tsiolkovsky:**
  $$\frac{m_0}{m_f} = e^{\Delta v / v_e}, \qquad m_{\text{propelente}} = m_f\left(e^{\Delta v / v_e} - 1\right)$$
- **Lógica en la simulación:** Despega en vertical desde la Tierra, ejecuta giro gravitacional (*Gravity Turn*) y al quemar combustible reduce $m(t)$, aumentando su aceleración $a = F/m(t)$. No produce dilatación temporal apreciable ($\gamma \approx 1.0000$).

### 4.2 Propulsión por Antimateria (Beam-Core Relativista) y Relatividad Especial
- **Principio físico:** Aniquilación protón–antiprotón ($p + \bar{p} \to \pi^{\pm} + \pi^0$) dirigida por tobera magnética ($v_e = 0.50c$), operando a velocidades relativistas ($0.20c$–$0.35c$).
- **Ecuación relativista del cohete (aceleración y desaceleración completa con $v_e = 0.5c$):**
  $$\frac{m_0}{m_f} = \left(\frac{1 + \beta}{1 - \beta}\right)^{c / v_e} = \left(\frac{1 + \beta}{1 - \beta}\right)^2, \qquad \beta = \frac{v}{c}$$
- **Dinámica y Dilatación Temporal de Einstein (integrada en vivo):**
  $$\gamma(t) = \frac{1}{\sqrt{1 - \beta(t)^2}}, \qquad d\tau = \frac{dt_{\text{Tierra}}}{\gamma(t)}, \qquad E_k = (\gamma - 1) m c^2$$
- **Óptica relativista en cabina (`CockpitExteriorView.cs` y `CockpitManager.cs`):**
  - **Aberración relativista de la luz:** $\cos\theta' = \frac{\cos\theta + \beta}{1 + \beta\cos\theta}$ (las estrellas se concentran hacia la proa, *headlight effect*).
  - **Expansión de campo de visión (FOV):** aumenta suavemente desde $65^\circ$ hasta $90^\circ$ conforme crece $\beta$.
  - **Corrimiento Doppler:** desplazamiento espectral hacia el cian/azul en la proa y hacia el rojo/ámbar en la periferia.

### 4.3 Motor de Curvatura de Alcubierre (Métrica Warp)
- **Principio físico:** En lugar de acelerar la nave localmente a través del espacio, contrae el espacio-tiempo delante ($\theta < 0$) y lo expande detrás ($\theta > 0$) mediante densidad de energía negativa Casimir ($\rho < 0$).
- **Función de forma de Alcubierre y tasa de expansión (`PropulsionPhysics.cs`):**
  $$f(r_s) = \frac{\tanh(\sigma(r_s + R)) - \tanh(\sigma(r_s - R))}{2\tanh(\sigma R)}, \qquad \theta = \frac{v_s}{c}\frac{x}{r_s} f'(r_s)$$
- **Lógica en la simulación:**
  - Aceleración propia nula ($a^\mu = 0 \implies 0.00\text{ g}$ inerciales) y sincronía exacta de relojes ($d\tau = dt_{\text{Tierra}}$, $\gamma_{\text{interior}} = 1$).
  - Al encender el campo Warp, se activa la **lente gravitacional de fotones** (deflexión radial de estrellas alrededor de la garganta frontal y anillos de contracción/expansión visibles tanto desde cabina como desde el exterior).

---

## 5. Agujero Negro Relativista (Métrica de Schwarzschild)

Para Sagitario A* y Cygnus X-1 (`BlackHoleAccretion.shader` y `CockpitExteriorView.cs`), la visualización se fundamenta en la óptica de fotones de Schwarzschild:

- **Radio de Schwarzschild:** $r_s = \frac{2 G M}{c^2}$
- **Esfera de fotones (órbita inestable de la luz):** $r_{\text{ph}} = 1.5\,r_s$
- **Radio aparente de la sombra negra:** $b_{\text{crit}} = \frac{3\sqrt{3}}{2}\,r_s \approx 2.598\,r_s$
- **Deflexión gravitacional de Einstein:** $\Delta\alpha \approx \frac{2 r_s}{b}$

**Traducción visual en el shader:**
1. Sombra central absolutamente negra para rayos con parámetro de impacto $b < b_{\text{crit}}$.
2. Anillo brillante de fotones justo en el borde $b_{\text{crit}}$.
3. Disco de acreción ecuatorial incandescente en rotación con **asimetría Doppler relativista** (lado que se acerca más brillante/blanco-amarillo; lado que se aleja rojo oscuro).
4. **Lente gravitacional polar:** la luz emitida por la parte trasera del disco se curva sobre los polos superior e inferior formando el característico halo doble sobre y debajo de la sombra.

---

## 6. Física Electromagnética, Radiación y Soporte Vital

### 6.1 Deflector Magnético ISM (Fuerza de Lorentz)
El escudo electromagnético desvía protones del medio interestelar (ISM) mediante la fuerza de Lorentz $\vec{F} = q(\vec{v} \times \vec{B})$. En `PropulsionPhysics.ComputeLorentzDeflectionEfficiency()` se calcula el **radio de giro de Larmor relativista**:

$$r_L = \frac{\gamma\, m_p\, v}{q_e\, B}$$

Cuanto mayor es el campo magnético $B$ (Teslas, modulable por el usuario), menor es $r_L$ y mayor la eficiencia de deflexión frente a radiación y erosión por polvo ISM.

### 6.2 Atenuación de Radiación y Soporte Vital en Cabina (`ShipConstruction.cs`)
- **Radiación cósmica y solar:** Combina radiación galáctica de fondo (GCR) y flujo solar que decae con el inverso del cuadrado de la distancia ($\propto 1/r_{\text{UA}}^2$), atenuados por blindaje estructural, espesor HVL (ley tipo Beer-Lambert), deflexión magnética de Lorentz y deflexión geodésica Casimir.
- **Presión parcial de oxígeno ($p\text{O}_2$):**
  $$p\text{O}_2 = P_{\text{cabina}} \cdot \frac{\%\text{O}_2}{100}$$
  - $p\text{O}_2 < 16\text{ kPa}$: advertencia de hipoxia; $p\text{O}_2 < 9.5\text{ kPa}$ sostenido: fallo letal de soporte vital.
  - $P_{\text{cabina}} > 135\text{ kPa}$: estrés estructural en mamparos; $\%\text{O}_2 > 30\%$ con reactor sobrecalentado: riesgo de incendio.
- **Balance térmico y sobreempuje:** Operar por encima del `105%` (hasta `180%`) penaliza cuadráticamente el consumo de propelente ($\propto \text{throttle}^2$) y eleva el estrés térmico del reactor hasta explosión térmica (`100%`) si la refrigeración es insuficiente.

---

## 7. Escalas Visuales y Aproximaciones Controladas

Para que fenómenos separados por más de 12 órdenes de magnitud (desde una cabina de $2.5\text{ m}$ hasta Andrómeda a $2.537\text{ millones de años luz}$) sean comprensibles e interactivos:
- **Mapa 2D:** Usa compresión espacial logarítmica por tramos (`SpaceConstants.RealDistanceToVisualUnits`) y 3 vistas dedicadas (*Sistema Local Tierra–Luna*, *Sistema Solar*, *Escala Interestelar*).
- **Diámetro angular solar en 3D:** Escala inversamente con la distancia real al Sol ($\theta_{\odot} \propto 1 / d_{\text{UA}}$) y desaparece al abandonar el Sistema Solar ($> 85\text{ UA}$).
- **Tasas de tiempo:** `1x` equivale estrictamente a $1\text{ segundo real/segundo}$, con multiplicadores explícitos desde `0.1x` hasta `1Gx` para observar órbitas planetarias y viajes interestelares sin alterar las ecuaciones físicas.
