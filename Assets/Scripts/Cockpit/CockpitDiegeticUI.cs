using System;
using UnityEngine;
using UnityEngine.UI;

namespace Alcubierre.Cockpit
{
    /// <summary>
    /// Instantánea completa de telemetría del vuelo para renderizar directamente
    /// dentro de las pantallas físicas negras integradas en cada nave (Display Diegético + Sonar 2D).
    /// </summary>
    public struct ShipTelemetrySnapshot
    {
        public PropulsionMode mode;
        public string destinationName;
        public Color targetColor;
        public bool canLandOnTarget;
        public double remainingDistanceKm;
        public double totalDistanceKm;
        public double distanceCoveredKm;
        public double distanceToSunAU;
        public float flightProgress;
        public double currentVelocityKms;
        public double velocityFractionC;
        public double lorentzGamma;
        public double feltGForce;
        public double elapsedTimeEarthSec;
        public double elapsedTimeShipSec;
        public double etaEarthSec;
        public double timeRateMultiplier;
        public float fuelFraction;
        public double remainingFuelKg;
        public double exoticEnergyJoules;
        public float hullIntegrityPct;
        public double radiationDose_mSv;
        public float thermalStressPct;
        public float warpStabilityPct;
        public bool isISMDeflectorActive;
        public bool isFlying;
        public bool isPaused;
        public bool isAutopilot;
        public float throttlePct;
        public float courseDeviationDeg;
        public float pitchDeviationDeg;
        public double lateralDriftKm;
        public AlertLevel alertLevel;
        public string alertMessage;
        public string materialTierName;
        public double shieldThicknessCm;
        public string currentZoneName;
        public float cabinPressureKpa;
        public float oxygenPercent;
        public float coolingPowerPct;
        public float shieldPowerPct;
        public float reactorMixturePct;
        public bool isTerminalLanding;
        public double landingAltitudeKm;
        public double descentVelocityMs;

        // Física mecánica tradicional, gravitacional y electromagnética en tiempo real
        public double totalMassKg;
        public double kineticEnergyJ;
        public double potentialEnergyJ;
        public double momentumKgMs;
        public double localGravityMs2;
        public double atmosphericDragMs2;
        public double magneticFieldTesla;
        public float lorentzDeflectionPct;
        public bool isInertialCoast;
    }

    /// <summary>
    /// Administra todas las pantallas 3D negras de alta nitidez integradas en cada nave:
    /// Nav Central, Consola Izquierda, Consola Derecha, Sonar/Mini-Mapa 2D en Tiempo Real,
    /// Monitor de Cubierta Central y Monitor de Ingeniería.
    /// </summary>
    public class CockpitDiegeticUI : MonoBehaviour
    {
        private static Font cachedFont;

        // 1. Pantalla Central de Navegación (NavScreen)
        private Text navHeaderText;
        private Text navBodyText;
        private Text navTimeText;
        private Image navProgressFill;

        // 2. Consola Izquierda (Propulsión / Reactores / Combustible)
        private Text leftTitleText;
        private Text leftBodyText;
        private Image leftBarFill;

        // 3. Consola Derecha (Supervivencia / Casco / Radiación)
        private Text rightTitleText;
        private Text rightBodyText;
        private Image rightHullFill;
        private Image rightRadFill;

        // 4. Pantalla de Sonar / Mini-Mapa 2D en Tiempo Real (integrada en el puente)
        private RawImage radarImage;
        private Text radarStatusText;
        private Texture2D radarTex;
        private Color32[] radarBasePixels;
        private Color32[] radarWorkPixels;
        private const int RadarSize = 144;
        private float lastRadarRedrawTime = -1f;

        // 5. Monitor Zona 2 (Módulo Habitacional / Bio-Lab / Observatorio)
        private Text midDeckBodyText;

        // 6. Monitor Zona 3 (Ingeniería / Motores / Anillos Casimir)
        private Text engineeringBodyText;

        private Color themeAccent;

        private static Font GetUIFont()
        {
            if (cachedFont != null) return cachedFont;
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (cachedFont == null)
            {
                try { cachedFont = Font.CreateDynamicFontFromOSFont("Consolas", 20); } catch { }
            }
            if (cachedFont == null)
            {
                try { cachedFont = Font.CreateDynamicFontFromOSFont("Arial", 20); } catch { }
            }
            return cachedFont;
        }

        public void InitializeScreens(
            Color accentColor,
            Transform navScreenTransform, Vector2 navSizeMeters,
            Vector3 leftPanelPos, Quaternion leftPanelRot, Vector2 leftSizeMeters,
            Vector3 rightPanelPos, Quaternion rightPanelRot, Vector2 rightSizeMeters,
            Vector3 radarPanelPos, Quaternion radarPanelRot, Vector2 radarSizeMeters,
            Vector3 midDeckPanelPos, Quaternion midDeckPanelRot, Vector2 midDeckSizeMeters,
            Vector3 engPanelPos, Quaternion engPanelRot, Vector2 engSizeMeters)
        {
            themeAccent = accentColor;
            Color pureBlackBg = new Color(0.015f, 0.022f, 0.038f, 1.0f);

            // 1. Pantalla Central de Navegación sobre su soporte negro
            if (navScreenTransform != null)
            {
                Vector3 pos = navScreenTransform.localPosition + navScreenTransform.localRotation * new Vector3(0f, 0f, -0.022f);
                var navCanvas = CreateWorldCanvas("Diegetic_NavCanvas", transform, pos, navScreenTransform.localRotation, navSizeMeters, 880, 500, pureBlackBg, accentColor);
                navHeaderText = AddText(navCanvas, "NavHeader", new Vector2(0f, 198f), new Vector2(820f, 50f), 26, TextAnchor.MiddleLeft, accentColor, FontStyle.Bold);
                navBodyText = AddText(navCanvas, "NavBody", new Vector2(0f, 52f), new Vector2(820f, 215f), 22, TextAnchor.UpperLeft, Color.white, FontStyle.Normal);
                navTimeText = AddText(navCanvas, "NavTime", new Vector2(0f, -120f), new Vector2(820f, 108f), 21, TextAnchor.UpperLeft, new Color(0.75f, 0.94f, 1f), FontStyle.Normal);
                navProgressFill = AddBar(navCanvas, "NavProgress", new Vector2(0f, -206f), new Vector2(820f, 22f), accentColor);
            }

            // 2. Consola Izquierda (Propulsión & Combustible)
            var leftCanvas = CreateWorldCanvas("Diegetic_LeftConsole", transform, leftPanelPos, leftPanelRot, leftSizeMeters, 520, 360, pureBlackBg, accentColor);
            leftTitleText = AddText(leftCanvas, "LeftTitle", new Vector2(0f, 136f), new Vector2(476f, 44f), 21, TextAnchor.MiddleLeft, accentColor, FontStyle.Bold);
            leftBodyText = AddText(leftCanvas, "LeftBody", new Vector2(0f, -8f), new Vector2(476f, 218f), 19, TextAnchor.UpperLeft, Color.white, FontStyle.Normal);
            leftBarFill = AddBar(leftCanvas, "LeftBar", new Vector2(0f, -138f), new Vector2(476f, 20f), accentColor);

            // 3. Consola Derecha (Integridad, Radiación & Alertas)
            var rightCanvas = CreateWorldCanvas("Diegetic_RightConsole", transform, rightPanelPos, rightPanelRot, rightSizeMeters, 520, 360, pureBlackBg, accentColor);
            rightTitleText = AddText(rightCanvas, "RightTitle", new Vector2(0f, 136f), new Vector2(476f, 44f), 21, TextAnchor.MiddleLeft, accentColor, FontStyle.Bold);
            rightBodyText = AddText(rightCanvas, "RightBody", new Vector2(0f, 18f), new Vector2(476f, 175f), 19, TextAnchor.UpperLeft, Color.white, FontStyle.Normal);
            rightHullFill = AddBar(rightCanvas, "HullBar", new Vector2(0f, -92f), new Vector2(476f, 16f), new Color(0.2f, 0.95f, 0.45f));
            rightRadFill = AddBar(rightCanvas, "RadBar", new Vector2(0f, -134f), new Vector2(476f, 16f), new Color(1f, 0.78f, 0.15f));

            // 4. Pantalla de Sonar / Mini-Mapa Táctico 2D en Tiempo Real
            var radarCanvas = CreateWorldCanvas("Diegetic_RadarCanvas", transform, radarPanelPos, radarPanelRot, radarSizeMeters, 460, 420, pureBlackBg, accentColor);
            AddText(radarCanvas, "RadarTitle", new Vector2(0f, 176f), new Vector2(420f, 38f), 20, TextAnchor.MiddleCenter, accentColor, FontStyle.Bold).text = "SONAR TÁCTICO 2D • TRAYECTORIA REAL";
            InitRadarDisplay(radarCanvas);
            radarStatusText = AddText(radarCanvas, "RadarStatus", new Vector2(0f, -158f), new Vector2(420f, 76f), 17, TextAnchor.UpperLeft, new Color(0.85f, 0.96f, 1f), FontStyle.Normal);

            // 5. Monitor Zona 2 (Módulo Habitacional / Bio-Lab / Observatorio)
            var midCanvas = CreateWorldCanvas("Diegetic_MidDeckMonitor", transform, midDeckPanelPos, midDeckPanelRot, midDeckSizeMeters, 780, 480, pureBlackBg, accentColor);
            AddText(midCanvas, "MidTitle", new Vector2(0f, 192f), new Vector2(720f, 48f), 26, TextAnchor.MiddleLeft, accentColor, FontStyle.Bold).text = "MONITOR DE CUBIERTA CENTRAL & SOPORTE VITAL";
            midDeckBodyText = AddText(midCanvas, "MidBody", new Vector2(0f, -20f), new Vector2(720f, 350f), 21, TextAnchor.UpperLeft, Color.white, FontStyle.Normal);

            // 6. Monitor Zona 3 (Sala de Motores / Reactor / Anillos Casimir)
            var engCanvas = CreateWorldCanvas("Diegetic_EngineeringMonitor", transform, engPanelPos, engPanelRot, engSizeMeters, 780, 480, pureBlackBg, accentColor);
            AddText(engCanvas, "EngTitle", new Vector2(0f, 192f), new Vector2(720f, 48f), 26, TextAnchor.MiddleLeft, accentColor, FontStyle.Bold).text = "TELEMETRÍA DE INGENIERÍA & PROPULSIÓN";
            engineeringBodyText = AddText(engCanvas, "EngBody", new Vector2(0f, -20f), new Vector2(720f, 350f), 21, TextAnchor.UpperLeft, Color.white, FontStyle.Normal);
        }

        private void InitRadarDisplay(RectTransform parent)
        {
            radarTex = new Texture2D(RadarSize, RadarSize, TextureFormat.RGBA32, false);
            radarTex.filterMode = FilterMode.Bilinear;
            radarTex.wrapMode = TextureWrapMode.Clamp;

            radarBasePixels = new Color32[RadarSize * RadarSize];
            radarWorkPixels = new Color32[RadarSize * RadarSize];

            Color32 bg = new Color32(4, 12, 20, 255);
            Color32 grid = new Color32(10, 34, 48, 255);
            Color32 ring = new Color32(16, 78, 96, 255);
            Color32 border = new Color32(30, 140, 175, 255);

            int half = RadarSize / 2;
            for (int y = 0; y < RadarSize; y++)
            {
                for (int x = 0; x < RadarSize; x++)
                {
                    int idx = y * RadarSize + x;
                    Color32 c = bg;

                    if (x % 24 == 0 || y % 24 == 0) c = grid;
                    float dist = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                    if (Mathf.Abs(dist - 24f) < 0.9f || Mathf.Abs(dist - 46f) < 0.9f || Mathf.Abs(dist - 66f) < 1.1f)
                    {
                        c = ring;
                    }
                    if (x <= 1 || x >= RadarSize - 2 || y <= 1 || y >= RadarSize - 2)
                    {
                        c = border;
                    }
                    radarBasePixels[idx] = c;
                }
            }

            GameObject go = new GameObject("Radar_TextureSurface");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0f, 22f);
            rt.sizeDelta = new Vector2(260f, 260f);
            radarImage = go.AddComponent<RawImage>();
            radarImage.texture = radarTex;
        }

        public void UpdateTelemetry(in ShipTelemetrySnapshot data)
        {
            string speedUnit = data.velocityFractionC >= 1.0
                ? $"{data.velocityFractionC:F1}c"
                : $"{(data.velocityFractionC * 100.0):F3}% c";

            string statusTag = data.isPaused
                ? "PAUSA"
                : (data.isFlying ? (data.isAutopilot ? "AUTO-VUELO" : "PILOTO MANUAL") : (data.flightProgress >= 0.999f ? "EN DESTINO" : "EN ÓRBITA / PAD"));

            if (navHeaderText != null)
            {
                navHeaderText.text = $"DESTINO: {data.destinationName.ToUpper()}  |  [{statusTag}]";
            }

            if (navBodyText != null)
            {
                string gStr = data.feltGForce <= 0.001 ? "0.00 g (Inercial)" : $"{data.feltGForce:F2} g";
                string coastTag = data.isInertialCoast ? " [INERCIA VACÍO]" : "";
                string line4 = data.isTerminalLanding
                    ? $"Alunizaje: Alt {data.landingAltitudeKm:N1} km | V.Desc {data.descentVelocityMs:F1} m/s | g={data.localGravityMs2:F2} m/s²"
                    : $"Progreso: {(data.flightProgress * 100f):F2}% | g={data.localGravityMs2:F2} m/s² | Arrastre={data.atmosphericDragMs2:F2} m/s²";

                navBodyText.text =
                    $"Distancia Restante:  {SpaceConstants.FormatDistance(data.remainingDistanceKm)}\n" +
                    $"Velocidad Real:      {data.currentVelocityKms:N2} km/s  ({speedUnit}){coastTag}\n" +
                    $"Aceleración / Empuje: {gStr}  |  {data.throttlePct:F0}% Throttle  |  γ={data.lorentzGamma:F4}\n" +
                    line4;
            }

            if (navTimeText != null)
            {
                string etaStr = data.etaEarthSec > 0 ? SpaceConstants.FormatTime(data.etaEarthSec) : "0.0 seg";
                navTimeText.text =
                    $"Tiempo Tierra:       {SpaceConstants.FormatTime(data.elapsedTimeEarthSec)}\n" +
                    $"Tiempo Nave (τ):     {SpaceConstants.FormatTime(data.elapsedTimeShipSec)}\n" +
                    $"Tasa Temporal:       {FormatTimeRate(data.timeRateMultiplier)}   |   Restante: {etaStr}";
            }

            if (navProgressFill != null)
            {
                SetBarFraction(navProgressFill, data.flightProgress, themeAccent);
            }

            // Consola Izquierda: Propelente / Reactor
            if (leftTitleText != null && leftBodyText != null)
            {
                if (data.mode == PropulsionMode.Chemical)
                {
                    leftTitleText.text = "TANQUES CRIOGÉNICOS LOX / LH2";
                    double lox = data.remainingFuelKg * 0.857;
                    double lh2 = data.remainingFuelKg * 0.143;
                    leftBodyText.text =
                        $"Propelente Total: {data.remainingFuelKg:N0} kg ({data.fuelFraction * 100f:F1}%)\n" +
                        $"LH2 (20.3 K):     {lh2:N0} kg\n" +
                        $"LOX (90.2 K):     {lox:N0} kg\n" +
                        $"Estrés Térmico:   {data.thermalStressPct:F1}%\n" +
                        $"Empuje Activo:    {data.throttlePct:F0}% ({(data.isFlying ? "IGNICIÓN" : "Standby")})";
                    SetBarFraction(leftBarFill, data.fuelFraction, data.fuelFraction < 0.2f ? Color.red : themeAccent);
                }
                else if (data.mode == PropulsionMode.Antimatter)
                {
                    leftTitleText.text = "TRAMPA PENNING & HAZ PIONES";
                    leftBodyText.text =
                        $"Propelente p-p̄:  {data.remainingFuelKg:N1} kg ({data.fuelFraction * 100f:F1}%)\n" +
                        $"Campo Magnético:  12.40 Tesla (YBCO)\n" +
                        $"Estrés Térmico:   {data.thermalStressPct:F1}%\n" +
                        $"Empuje Activo:    {data.throttlePct:F0}%\n" +
                        $"Escudo ISM:       {(data.isISMDeflectorActive ? "ACTIVO (2.5 MW)" : "OFF")}";
                    SetBarFraction(leftBarFill, data.fuelFraction, data.fuelFraction < 0.2f ? Color.red : themeAccent);
                }
                else
                {
                    leftTitleText.text = "RESONADOR CASIMIR (ρ < 0)";
                    leftBodyText.text =
                        $"Energía Exótica:  {data.exoticEnergyJoules:E2} J\n" +
                        $"Estabilidad f(rs):{data.warpStabilityPct:F1}%\n" +
                        $"Frecuencia Toro:  4.85 GHz | {data.throttlePct:F0}% Power\n" +
                        $"Dilatación dτ/dt: 1.0000 (Sincronizado)\n" +
                        $"Masa Reacción:    0 kg (Órbita Suspendida)";
                    SetBarFraction(leftBarFill, data.warpStabilityPct / 100f, data.warpStabilityPct < 50f ? Color.red : Color.cyan);
                }
            }

            // Consola Derecha: Integridad & Radiación
            if (rightTitleText != null && rightBodyText != null)
            {
                Color alertColor = data.alertLevel switch
                {
                    AlertLevel.Critical => new Color(1f, 0.25f, 0.25f),
                    AlertLevel.Failed => new Color(1f, 0.15f, 0.15f),
                    AlertLevel.Warning => new Color(1f, 0.82f, 0.2f),
                    _ => new Color(0.25f, 1f, 0.55f)
                };
                rightTitleText.text = $"SUPERVIVENCIA: {data.alertLevel.ToString().ToUpper()}";
                rightTitleText.color = alertColor;

                float pO2 = data.cabinPressureKpa * (data.oxygenPercent / 100f);
                rightBodyText.text =
                    $"Casco: {data.hullIntegrityPct:F1}%  |  Cabina: {data.cabinPressureKpa:F0} kPa (pO₂ {pO2:F1})\n" +
                    $"Radiación: {data.radiationDose_mSv:F2} / 3,500 mSv  |  Refrig: {data.coolingPowerPct:F0}%\n" +
                    $"Estado: {Truncate(data.alertMessage, 48)}";

                SetBarFraction(rightHullFill, data.hullIntegrityPct / 100f, data.hullIntegrityPct > 70f ? new Color(0.2f, 0.95f, 0.45f) : (data.hullIntegrityPct > 35f ? Color.yellow : Color.red));
                float radFrac = Mathf.Clamp01((float)(data.radiationDose_mSv / 3500.0));
                SetBarFraction(rightRadFill, radFrac, radFrac < 0.28f ? new Color(0.2f, 0.85f, 0.45f) : (radFrac < 0.7f ? Color.yellow : Color.red));
            }

            // Pantalla 4: Sonar / Mini-Mapa 2D en Tiempo Real
            if (radarTex != null && (Time.unscaledTime - lastRadarRedrawTime >= 0.035f))
            {
                lastRadarRedrawTime = Time.unscaledTime;
                RedrawRadarTexture(in data);
            }
            if (radarStatusText != null)
            {
                string pilotMode = data.isAutopilot ? "PILOTO AUTOMÁTICO" : "CONTROL MANUAL";
                radarStatusText.text =
                    $"Modo: {pilotMode}  |  Empuje: {data.throttlePct:F0}%\n" +
                    $"Desvío Rumbo: {data.courseDeviationDeg:+0.0;-0.0;0.0}° (Cab {data.pitchDeviationDeg:+0.0;-0.0;0.0}°) | Deriva: {data.lateralDriftKm:N0} km";
                radarStatusText.color = Mathf.Abs(data.courseDeviationDeg) > 14f
                    ? new Color(1f, 0.65f, 0.2f)
                    : (data.isAutopilot ? new Color(0.45f, 0.95f, 1f) : new Color(0.95f, 0.88f, 0.35f));
            }

            // Monitor Zona 2
            if (midDeckBodyText != null)
            {
                float pO2 = data.cabinPressureKpa * (data.oxygenPercent / 100f);
                midDeckBodyText.text =
                    $"• Chasis / Masa Real: {data.materialTierName} ({data.totalMassKg:N0} kg)\n" +
                    $"• Energía Ek / Ug:    {data.kineticEnergyJ:E2} J  |  {data.potentialEnergyJ:E2} J\n" +
                    $"• Momento p = γmv:    {data.momentumKgMs:E2} kg·m/s  |  g_local: {data.localGravityMs2:F2} m/s²\n" +
                    $"• Cabina / O₂:        {data.cabinPressureKpa:F1} kPa | O₂: {data.oxygenPercent:F1}% (pO₂: {pO2:F1} kPa)\n" +
                    $"• Campo Magnético B:  {data.magneticFieldTesla:F2} T (Deflexión Lorentz: {data.lorentzDeflectionPct:F0}%)\n" +
                    $"• Integridad Casco:   {data.hullIntegrityPct:F1}%  |  Dosis: {data.radiationDose_mSv:F2} mSv\n" +
                    $"• Reloj Tierra / Nave: {SpaceConstants.FormatTime(data.elapsedTimeEarthSec)} / {SpaceConstants.FormatTime(data.elapsedTimeShipSec)}";
            }

            // Monitor Zona 3
            if (engineeringBodyText != null)
            {
                if (data.mode == PropulsionMode.WarpDrive)
                {
                    engineeringBodyText.text =
                        $"• Sistema: Anillos Toroidales Alcubierre-White (Órbita Suspendida)\n" +
                        $"• Factor Warp Activo: W = {data.velocityFractionC:F1}c ({data.currentVelocityKms:N0} km/s)\n" +
                        $"• Energía Negativa:   {data.exoticEnergyJoules:E2} J (ρ < 0)\n" +
                        $"• Coherencia Métrica: {data.warpStabilityPct:F1}%\n" +
                        $"• Esclusa Exterior:   Presurizada para Paseo EVA Orbital\n" +
                        $"• Alerta Sistema:     {data.alertMessage}";
                }
                else if (data.mode == PropulsionMode.Antimatter)
                {
                    engineeringBodyText.text =
                        $"• Sistema: Reactor Beam-Core p + p̄ (187.3 MeV) & Tobera Magnética\n" +
                        $"• Velocidad Crucero:  {data.currentVelocityKms:N0} km/s ({speedUnit})\n" +
                        $"• Propelente Rest.:   {data.remainingFuelKg:N0} kg ({data.fuelFraction * 100f:F1}%)\n" +
                        $"• Estrés Térmico:     {data.thermalStressPct:F1}%\n" +
                        $"• Confinamiento:      12.40 T | Criostato He-4: 4.20 K\n" +
                        $"• Esclusa Exterior:   Descontaminación lista para EVA / Aterrizaje";
                }
                else
                {
                    engineeringBodyText.text =
                        $"• Sistema: Cohete Vertical LOX/LH2 (Isp = 452 s, ve = 4.43 km/s)\n" +
                        $"• Velocidad Crucero:  {data.currentVelocityKms:N1} km/s\n" +
                        $"• Masa Propelente:    {data.remainingFuelKg:N0} kg ({data.fuelFraction * 100f:F1}%)\n" +
                        $"• Estrés Térmico:     {data.thermalStressPct:F1}%\n" +
                        $"• Presión Cámara:     {(data.isFlying ? "206.4 bar (Nominal)" : "0.0 bar (Standby)")}\n" +
                        $"• Esclusa Exterior:   Lista para bajar a torre / superficie planetaria";
                }
            }
        }

        private void RedrawRadarTexture(in ShipTelemetrySnapshot data)
        {
            Array.Copy(radarBasePixels, radarWorkPixels, radarBasePixels.Length);

            Vector2 earthPx = new Vector2(24f, 24f);
            Vector2 destPx = new Vector2(RadarSize - 26f, RadarSize - 26f);

            // Línea de trayectoria nominal (punteada gris-cian)
            DrawLine(radarWorkPixels, earthPx, destPx, new Color32(45, 130, 155, 255), dashed: true);

            // Barrido de sonar giratorio cuando está en vuelo o en espera
            float sweepRad = Time.time * (data.isFlying ? 2.4f : 0.7f);
            Vector2 center = new Vector2(RadarSize * 0.5f, RadarSize * 0.5f);
            Vector2 sweepEnd = center + new Vector2(Mathf.Cos(sweepRad), Mathf.Sin(sweepRad)) * 64f;
            DrawLine(radarWorkPixels, center, sweepEnd, new Color32(18, 95, 78, 255), dashed: false);

            // Tierra (Origen)
            DrawCircle(radarWorkPixels, earthPx, 6, new Color32(50, 155, 255, 255));

            // Planeta / Estrella Destino
            Color32 dstCol = (Color32)new Color(
                Mathf.Clamp01(data.targetColor.r + 0.15f),
                Mathf.Clamp01(data.targetColor.g + 0.15f),
                Mathf.Clamp01(data.targetColor.b + 0.15f),
                1f);
            DrawCircle(radarWorkPixels, destPx, 7, dstCol);

            // Posición real de la nave en el mini-mapa (incluye deriva lateral física visible!)
            Vector2 dir = (destPx - earthPx).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float devRatio = Mathf.Clamp((float)(data.lateralDriftKm / Math.Max(1.0, data.totalDistanceKm * 0.15)) * 34f, -34f, 34f);
            float yawTilt = Mathf.Clamp(data.courseDeviationDeg / 45f, -1f, 1f) * 16f;
            Vector2 shipPx = Vector2.Lerp(earthPx, destPx, Mathf.Clamp01(data.flightProgress)) + perp * (devRatio + yawTilt * 0.35f);
            shipPx.x = Mathf.Clamp(shipPx.x, 8f, RadarSize - 9f);
            shipPx.y = Mathf.Clamp(shipPx.y, 8f, RadarSize - 9f);

            // Línea de ruta real recorrida desde origen hasta nave
            DrawLine(radarWorkPixels, earthPx, shipPx, new Color32(0, 230, 180, 255), dashed: false);

            // Vector de rumbo actual de la proa (rotado por courseDeviationDeg)
            float baseAngle = Mathf.Atan2(dir.y, dir.x);
            float headingAngle = baseAngle - data.courseDeviationDeg * Mathf.Deg2Rad;
            Vector2 noseTip = shipPx + new Vector2(Mathf.Cos(headingAngle), Mathf.Sin(headingAngle)) * 13f;
            Color32 shipColor = Mathf.Abs(data.courseDeviationDeg) > 14f
                ? new Color32(255, 165, 35, 255)
                : new Color32(60, 255, 120, 255);
            DrawLine(radarWorkPixels, shipPx, noseTip, shipColor, dashed: false);
            DrawCircle(radarWorkPixels, shipPx, 4, shipColor);

            radarTex.SetPixels32(radarWorkPixels);
            radarTex.Apply(false);
        }

        private static void DrawCircle(Color32[] pixels, Vector2 center, int radius, Color32 col)
        {
            int cx = Mathf.RoundToInt(center.x);
            int cy = Mathf.RoundToInt(center.y);
            int r2 = radius * radius;
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                if (y < 0 || y >= RadarSize) continue;
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 0 || x >= RadarSize) continue;
                    int dx = x - cx;
                    int dy = y - cy;
                    if (dx * dx + dy * dy <= r2)
                    {
                        pixels[y * RadarSize + x] = col;
                    }
                }
            }
        }

        private static void DrawLine(Color32[] pixels, Vector2 a, Vector2 b, Color32 col, bool dashed)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
            for (int i = 0; i <= steps; i++)
            {
                if (dashed && (i % 6 >= 3)) continue;
                float t = i / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                if (x >= 1 && x < RadarSize - 1 && y >= 1 && y < RadarSize - 1)
                {
                    pixels[y * RadarSize + x] = col;
                }
            }
        }

        public static string FormatTimeRate(double rate)
        {
            if (rate < 1.0) return $"{rate:F1}x ({rate:F1} s/s)";
            if (rate < 60.0) return $"{rate:F0}x ({rate:F0} s/s)";
            if (rate < 3600.0) return $"{rate:N0}x ({rate / 60.0:F1} min/s)";
            if (rate < 86400.0) return $"{rate:N0}x ({rate / 3600.0:F1} h/s)";
            if (rate < 86400.0 * 365.25) return $"{FormatCompactMult(rate)} ({rate / 86400.0:F1} días/s)";
            return $"{FormatCompactMult(rate)} ({rate / (86400.0 * 365.25):F1} años/s)";
        }

        public static string FormatCompactMult(double rate)
        {
            if (rate >= 1e9) return $"{rate / 1e9:0.#}Gx";
            if (rate >= 1e6) return $"{rate / 1e6:0.#}Mx";
            if (rate >= 1e3) return $"{rate / 1e3:0.#}Kx";
            return $"{rate:0.#}x";
        }

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= maxLen ? s : s.Substring(0, maxLen - 3) + "...";
        }

        private RectTransform CreateWorldCanvas(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector2 sizeMeters, float pxWidth, float pxHeight, Color bgColor, Color borderColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            float scaleX = sizeMeters.x / pxWidth;
            float scaleY = sizeMeters.y / pxHeight;
            go.transform.localScale = new Vector3(scaleX, scaleY, Mathf.Min(scaleX, scaleY));

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(pxWidth, pxHeight);

            Image borderImg = go.AddComponent<Image>();
            borderImg.color = new Color(borderColor.r, borderColor.g, borderColor.b, 0.72f);

            GameObject inner = new GameObject("InnerPanel");
            inner.transform.SetParent(rt, false);
            RectTransform innerRt = inner.AddComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(6f, 6f);
            innerRt.offsetMax = new Vector2(-6f, -6f);
            Image bgImg = inner.AddComponent<Image>();
            bgImg.color = bgColor;

            return innerRt;
        }

        private Text AddText(RectTransform parent, string name, Vector2 anchoredPos, Vector2 size, int fontSize, TextAnchor alignment, Color color, FontStyle style)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text t = go.AddComponent<Text>();
            t.font = GetUIFont();
            t.fontSize = fontSize;
            t.alignment = alignment;
            t.color = color;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.15f;
            return t;
        }

        private Image AddBar(RectTransform parent, string name, Vector2 anchoredPos, Vector2 size, Color fillColor)
        {
            GameObject bgObj = new GameObject(name + "_Bg");
            bgObj.transform.SetParent(parent, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchoredPosition = anchoredPos;
            bgRt.sizeDelta = size;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.10f, 0.14f, 0.20f, 1f);

            GameObject fillObj = new GameObject(name + "_Fill");
            fillObj.transform.SetParent(bgRt, false);
            RectTransform fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = fillColor;
            return fillImg;
        }

        private static void SetBarFraction(Image bar, float frac, Color color)
        {
            if (bar == null) return;
            bar.color = color;
            bar.rectTransform.localScale = new Vector3(Mathf.Clamp01(frac), 1f, 1f);
        }
    }
}
