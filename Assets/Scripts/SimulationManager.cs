using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Alcubierre.Cockpit;

namespace Alcubierre
{
    public enum ViewPerspective
    {
        CockpitPOV3D,   // Vista en primera persona dentro de la cabina 3D
        TacticalMap2D   // Mapa orbital general para planificación astronómica
    }

    public enum SimulationUIState
    {
        MainMenu,           // Menú principal centrado con catálogo de 5 simulaciones y configuración
        PreFlightChecklist, // Modal interactivo de lista de comprobación de subsistemas antes del despegue
        InFlight,           // Simulación activa en ejecución (Cabina 3D POV o Mapa Táctico 2D)
        Paused              // Menú de pausa modal centrado con reanudar, reiniciar y opciones
    }

    /// <summary>
    /// Controlador principal de la simulación astronómica completa.
    /// Integra el Sistema Solar completo, hitos interestelares, cuadrícula astronómica,
    /// cámara multiescala libre/seguimiento, visualización normalizada sin superposiciones
    /// y cálculo analítico estricto según la física de Tsiolkovsky, Antimateria y Alcubierre Warp.
    /// </summary>
    public class SimulationManager : MonoBehaviour
    {
        [Header("--- NAVEGACIÓN Y ESTADO DE SIMULACIÓN ---")]
        public SimulationUIState currentUIState = SimulationUIState.MainMenu;
        public ViewPerspective currentPerspective = ViewPerspective.CockpitPOV3D;
        public PropulsionMode selectedPropulsion = PropulsionMode.Chemical;
        public int selectedDestinationIndex = 3; // Por defecto: Luna (Simulación 1)
        public string originBodyName = "Tierra (Origen de Referencia)";

        [Header("--- CONTROL DE TIEMPO Y ACELERACIÓN (TIME CONTROLS & REWIND) ---")]
        public double timeWarpMultiplier = 1.0;
        public bool isPaused = false;
        public bool isRewinding = false;
        public float baseFlightDurationSec = 180f;

        [Header("--- CONFIGURACIÓN DE NAVE Y TALLER (ASTILLERO) ---")]
        public ShipConfiguration shipConfig = new ShipConfiguration();
        public ShipSurvivalSystem survivalSystem = new ShipSurvivalSystem();
        private int mainMenuTab = 0; // 0 = 5 Misiones, 1 = Taller de Ensamblaje, 2 = Configuración Libre

        [Header("--- PROTOCOLO DE DESPEGUE & CUENTA REGRESIVA ---")]
        public bool[] preFlightChecks = new bool[5];
        public float launchCountdownTimer = -1f;
        public const float LaunchCountdownDuration = 3.5f;
        public bool isInspectingDashboard = false;
        private float launchBannerFadeTimer = 0f;

        [Header("--- DINÁMICA ORBITAL & ESTADO DE ATERRIZAJE ---")]
        public bool isMissionSuccessModalOpen = false;
        private Vector3 departureOriginPos = Vector3.zero;

        [Header("--- VISIBILIDAD DE INTERFAZ ---")]
        public bool showHUD = true;
        public bool showFloatingExtraHUD = false; // Estadísticas integradas por defecto en las pantallas 3D de la nave

        [Header("--- VARIABLES EN EJECUCIÓN (TELEMETRÍA) ---")]
        [SerializeField] private bool isFlying = false;
        [SerializeField] private float flightProgress = 0f;
        [SerializeField] private double flightElapsedTimeEarth = 0.0;
        [SerializeField] private double flightElapsedTimeShip = 0.0;
        [SerializeField] private double currentDistanceCoveredKm = 0.0;
        [SerializeField] private double currentRemainingDistanceKm = 0.0;
        [SerializeField] private double currentVelocityKms = 0.0;
        [SerializeField] private double currentLorentzGamma = 1.0;
        [SerializeField] private double currentGForce = 0.0;
        [SerializeField] private double currentRemainingFuelKg = 1000.0;
        [SerializeField] private string flightStatus = "Listo para iniciar simulación.";

        [Header("--- CONTROL DE PILOTO (AUTOMÁTICO VS MANUAL) ---")]
        public bool isAutopilotEnabled = true;
        public float manualThrottlePct = 100f;
        public float courseDeviationDeg = 0f;
        public float pitchDeviationDeg = 0f;
        public double lateralDriftKm = 0.0;
        public double extraManualFuelBurnKg = 0.0;

        [Header("--- VARIABLES FÍSICAS DE SUBSISTEMAS Y ALUNIZAJE ---")]
        public float cabinPressureKpa = 101.3f;
        public float oxygenPercent = 21.0f;
        public float coolingPowerPct = 100f;
        public float shieldPowerPct = 100f;
        public float reactorMixturePct = 100f;
        public bool showSubsystemControls = false;
        public double landingAltitudeKm = 0.0;
        public double descentVelocityMs = 0.0;

        [Header("--- FÍSICA MECÁNICA, GRAVITACIONAL Y ELECTROMAGNÉTICA EN TIEMPO REAL ---")]
        public double currentTotalMassKg = 1000.0;
        public double currentKineticEnergyJ = 0.0;
        public double currentPotentialEnergyJ = 0.0;
        public double currentMomentumKgMs = 0.0;
        public double currentLocalGravityMs2 = 9.80665;
        public double currentAtmosphericDragMs2 = 0.0;
        public double currentMagneticFieldTesla = 0.0;
        public float currentLorentzDeflectionPct = 0f;
        private bool isInertialCoast = false;
        private double currentVelocityFractionC = 0.0;
        private Vector3 manualOrbitalOffset2D = Vector3.zero;
        private bool isPresetMissionActive = false;
        private bool defaultISMDeflectorForPreset = false;
        private bool hangarPreviewEnabled = false;
        private bool routeMapPreviewEnabled = false;
        private PropulsionMode lastHangarPreviewMode = PropulsionMode.Chemical;

        // Componentes y referencias visuales
        private GameObject cosmos2DRoot;
        private List<CelestialBody> celestialBodies = new List<CelestialBody>();
        private CelestialBody earthBody;
        private CelestialBody sunBody;
        private CelestialBody targetBody;
        private GameObject spaceshipObj;
        private LineRenderer trajectoryLine;
        private LineRenderer[] tickMarkers;
        private TrailRenderer shipTrail;
        private GameObject warpBubbleVisual;
        private SpaceCamera spaceCamera;
        private AstronomicalGrid astroGrid;
        private CockpitManager cockpitManager;

        // Estilos e imágenes para la interfaz gráfica escalada
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle headerStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle panelBoxStyle;
        private GUIStyle presetCardStyle;
        private GUIStyle presetTitleStyle;
        private GUIStyle telemetryCardStyle;
        private GUIStyle buttonPrimaryStyle;
        private GUIStyle buttonSecondaryStyle;

        private Texture2D texPanelDark;
        private Texture2D texPanelAccent;
        private Texture2D texButtonPrimary;
        private Texture2D texButtonPrimaryHover;
        private Texture2D texButtonSecondary;
        private Texture2D texButtonSecondaryHover;
        private Texture2D texBarGreen;
        private Texture2D texBarCyan;
        private Texture2D texBarRed;
        private Texture2D texBarYellow;
        private Texture2D texAlertGreen;
        private Texture2D texAlertAmber;
        private Texture2D texAlertRed;
        private Texture2D texVignette;
        private bool stylesInitialized = false;

        // Sprites de planetas y fondos
        private Sprite earthSprite;
        private Sprite sunSprite;
        private Sprite mercurySprite;
        private Sprite venusSprite;
        private Sprite marsSprite;
        private Sprite moonSprite;
        private Sprite jupiterSprite;
        private Sprite saturnSprite;
        private Sprite uranusSprite;
        private Sprite neptuneSprite;
        private Sprite plutoSprite;
        private Sprite asteroidSprite;
        private Sprite shipSprite;
        private Sprite spaceBgSprite;

        // Estructura de datos para los cuerpos celestes del escenario
        public struct CelestialData
        {
            public string name;
            public double distanceKm;
            public double distanceAU;
            public Vector2 visualPos;
            public float visualDiameter;
            public Color color;
            public BodyCategory category;
            public string description;
        }

        private CelestialData[] fullCosmosData;
        private List<GameObject> asteroidBeltObjects = new List<GameObject>();

        private void Awake()
        {
            LoadAllSprites();
            InitializeCosmosData();
        }

        private void Start()
        {
            // 1. Construir entorno visual con escalas y separaciones normalizadas bajo Cosmos2D_Root
            BuildCosmosEnvironment();
            SetupSpaceship();
            SetupTrajectoryAndTrail();
            SetupAstronomicalGrid();

            // 2. Configurar cámara 2D
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.015f, 0.018f, 0.035f);
                spaceCamera = cam.GetComponent<SpaceCamera>() ?? cam.gameObject.AddComponent<SpaceCamera>();
                spaceCamera.enabled = false;
            }

            // 3. Inicializar Ecosistema de Cabinas 3D (Cockpit POV)
            GameObject cockpitObj = new GameObject("CockpitManager_Root");
            cockpitObj.transform.position = new Vector3(0f, 0f, -250f);
            cockpitManager = cockpitObj.AddComponent<CockpitManager>();
            cockpitManager.SetCockpitMode(selectedPropulsion);

            // 3b. Inicializar Soporte Universal de Mando (Xbox / PlayStation + Puntero Virtual)
            if (GetComponent<GamepadVirtualCursor>() == null)
            {
                gameObject.AddComponent<GamepadVirtualCursor>();
            }

            // 4. Configurar misión precalibrada inicial (Simulación 1: Luna Química)
            ApplyPresetConfiguration(1);
            DrawView();

            // 5. Calibrar perspectiva inicial y abrir en el Menú Principal Centrado
            currentUIState = SimulationUIState.MainMenu;
            ApplyPerspective();

            Debug.Log($"[Simulación Iniciada] Pantalla de inicio centrada lista. Origen: {originBodyName} | Destino: {targetBody?.bodyName}");
        }

        private void Update()
        {
            // Sincronizar previsualización 3D giratoria en Astillero (Tab 1) o Mapa 2D Real en Planificador (Tab 2)
            bool wantHangar = (currentUIState == SimulationUIState.MainMenu && mainMenuTab == 1);
            bool wantRouteMap = (currentUIState == SimulationUIState.MainMenu && mainMenuTab == 2);

            if (cockpitManager != null && (wantHangar != hangarPreviewEnabled || (wantHangar && lastHangarPreviewMode != selectedPropulsion)))
            {
                hangarPreviewEnabled = wantHangar;
                lastHangarPreviewMode = selectedPropulsion;
                if (wantHangar)
                {
                    routeMapPreviewEnabled = false;
                    if (cosmos2DRoot != null) cosmos2DRoot.SetActive(false);
                    if (spaceCamera != null) spaceCamera.enabled = false;
                    cockpitManager.SetHangarPreviewMode(true, selectedPropulsion);
                }
                else
                {
                    cockpitManager.SetHangarPreviewMode(false, selectedPropulsion);
                    if (!wantRouteMap) ApplyPerspective();
                }
            }

            if (wantRouteMap != routeMapPreviewEnabled)
            {
                routeMapPreviewEnabled = wantRouteMap;
                if (wantRouteMap)
                {
                    if (cockpitManager != null)
                    {
                        cockpitManager.SetHangarPreviewMode(false, selectedPropulsion);
                        cockpitManager.DisableCockpitPOV();
                        cockpitManager.gameObject.SetActive(false);
                    }
                    if (cosmos2DRoot != null) cosmos2DRoot.SetActive(true);
                    if (Camera.main != null)
                    {
                        Camera.main.backgroundColor = new Color(0.004f, 0.005f, 0.010f);
                        Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    }
                    if (spaceCamera != null)
                    {
                        spaceCamera.enabled = true;
                        spaceCamera.CenterOnPosition(new Vector3(-6f, 0f, -10f), 38f);
                    }
                }
                else if (!wantHangar)
                {
                    ApplyPerspective();
                }
            }

            if (currentPerspective == ViewPerspective.CockpitPOV3D)
            {
                if (spaceCamera != null && spaceCamera.enabled)
                {
                    spaceCamera.enabled = false;
                }
            }

            HandleKeyboardShortcuts();

            // Dinámica orbital Kepleriana y rotación axial en tiempo real de los cuerpos celestes
            float orbitalTimeScale = isPaused ? 0f : (float)timeWarpMultiplier;
            if (earthBody != null)
            {
                earthBody.UpdateOrbitalMotion(orbitalTimeScale, Time.deltaTime);
            }
            for (int b = 0; b < celestialBodies.Count; b++)
            {
                if (celestialBodies[b] != null)
                {
                    celestialBodies[b].UpdateOrbitalMotion(orbitalTimeScale, Time.deltaTime);
                }
            }

            // Traslación orbital de los asteroides del cinturón alrededor del Sol
            if (asteroidBeltObjects != null && orbitalTimeScale > 0f)
            {
                Vector3 sunCenter = (sunBody != null) ? sunBody.transform.position : new Vector3(-14f, 0f, 0f);
                float astSpeed = 0.000004f * orbitalTimeScale * Time.deltaTime;
                for (int a = 0; a < asteroidBeltObjects.Count; a++)
                {
                    if (asteroidBeltObjects[a] != null)
                    {
                        asteroidBeltObjects[a].transform.RotateAround(sunCenter, Vector3.forward, astSpeed);
                    }
                }
            }

            // Si la nave está en reposo previa al despegue, acompaña el movimiento orbital terrestre
            if (!isFlying && spaceshipObj != null && earthBody != null)
            {
                spaceshipObj.transform.position = earthBody.transform.position + new Vector3(0.9f, 0.3f, 0f);
            }

            // Secuencia cinemática de cuenta regresiva de despegue (3, 2, 1... IGNICIÓN)
            if (launchCountdownTimer > 0f)
            {
                launchCountdownTimer -= Time.deltaTime;
                if (launchCountdownTimer <= 0f)
                {
                    launchCountdownTimer = 0f;
                    launchBannerFadeTimer = 1.6f;
                    if (cockpitManager != null) cockpitManager.TriggerCatastropheShake(false, 0f);
                    StartFlight();
                }
                else
                {
                    float tProgress = 1f - (launchCountdownTimer / LaunchCountdownDuration);
                    if (cockpitManager != null && selectedPropulsion != PropulsionMode.WarpDrive)
                    {
                        cockpitManager.TriggerCatastropheShake(true, 0.2f + tProgress * 0.7f);
                    }
                }
            }
            else if (launchBannerFadeTimer > 0f)
            {
                launchBannerFadeTimer -= Time.deltaTime;
            }

            // Evolución cinemática y física del vuelo
            if (isFlying && !isPaused && timeWarpMultiplier > 0.0)
            {
                Simulate();
            }
            else if (!isFlying && flightProgress >= 0.999f && !isPaused && !survivalSystem.isMissionFailed && timeWarpMultiplier > 0.0)
            {
                // Simulación continua tras aterrizar o entrar en órbita: el reloj, el cielo 3D y las órbitas NO se congelan
                double dtPost = (double)Time.deltaTime * Math.Max(0.0, timeWarpMultiplier);
                flightElapsedTimeEarth += dtPost;
                flightElapsedTimeShip += dtPost;
                if (spaceshipObj != null && targetBody != null)
                {
                    spaceshipObj.transform.position = targetBody.transform.position + new Vector3(0.45f, 0.25f, 0f);
                }
            }

            // Actualización continua de telemetría hacia las pantallas diegéticas e instrumentos 3D de la nave
            if (cockpitManager != null)
            {
                FlightCalculation calc = (targetBody != null)
                    ? PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage)
                    : default;

                float fuelRatio = (calc.fuelMassKg > 0.0)
                    ? Mathf.Clamp01((float)(currentRemainingFuelKg / calc.fuelMassKg))
                    : 1.0f;

                bool isWarning = (survivalSystem.currentAlert == AlertLevel.Warning || fuelRatio < 0.20f);
                bool isCritical = (survivalSystem.currentAlert == AlertLevel.Critical || survivalSystem.currentAlert == AlertLevel.Failed || fuelRatio < 0.05f);

                double etaEarthSec = Math.Max(0.0, calc.travelTimeEarthSeconds - flightElapsedTimeEarth);
                MaterialProperties matProps = ShipConfiguration.GetProperties(shipConfig.materialTier);

                ShipTelemetrySnapshot snapshot = new ShipTelemetrySnapshot
                {
                    mode = selectedPropulsion,
                    destinationName = targetBody != null ? targetBody.bodyName : "Sin Destino",
                    targetColor = targetBody != null ? targetBody.orbitColor : Color.cyan,
                    canLandOnTarget = targetBody != null && targetBody.canLandOnSurface,
                    remainingDistanceKm = currentRemainingDistanceKm,
                    totalDistanceKm = targetBody != null ? targetBody.distanceFromEarthKm : 0.0,
                    distanceCoveredKm = currentDistanceCoveredKm,
                    distanceToSunAU = targetBody != null
                        ? (1.0 + (((targetBody.bodyName.Contains("Luna") ? 1.0 : targetBody.realDistanceAU) - 1.0) * flightProgress))
                        : 1.0,
                    flightProgress = flightProgress,
                    currentVelocityKms = isFlying ? currentVelocityKms : 0.0,
                    velocityFractionC = isFlying ? currentVelocityFractionC : 0.0,
                    lorentzGamma = isFlying ? currentLorentzGamma : 1.0,
                    feltGForce = isFlying ? currentGForce : (flightProgress <= 0.001f && selectedPropulsion == PropulsionMode.Chemical ? 1.0 : 0.0),
                    elapsedTimeEarthSec = flightElapsedTimeEarth,
                    elapsedTimeShipSec = flightElapsedTimeShip,
                    etaEarthSec = etaEarthSec,
                    timeRateMultiplier = timeWarpMultiplier,
                    fuelFraction = fuelRatio,
                    remainingFuelKg = currentRemainingFuelKg,
                    exoticEnergyJoules = calc.exoticEnergyJoules,
                    hullIntegrityPct = survivalSystem.hullIntegrityPct,
                    radiationDose_mSv = survivalSystem.accumulatedRadiation_mSv,
                    thermalStressPct = survivalSystem.engineThermalStressPct,
                    warpStabilityPct = survivalSystem.warpBubbleStabilityPct,
                    isISMDeflectorActive = survivalSystem.isISMDeflectorActive,
                    isFlying = isFlying,
                    isPaused = isPaused,
                    isAutopilot = isAutopilotEnabled,
                    throttlePct = isAutopilotEnabled ? 100f : manualThrottlePct,
                    courseDeviationDeg = courseDeviationDeg,
                    pitchDeviationDeg = pitchDeviationDeg,
                    lateralDriftKm = lateralDriftKm,
                    alertLevel = survivalSystem.currentAlert,
                    alertMessage = survivalSystem.activeAlertMessage,
                    materialTierName = matProps.name,
                    shieldThicknessCm = shipConfig.GetShieldThicknessCm(),
                    currentZoneName = cockpitManager.GetCurrentZoneDisplayName(),
                    cabinPressureKpa = cabinPressureKpa,
                    oxygenPercent = oxygenPercent,
                    coolingPowerPct = coolingPowerPct,
                    shieldPowerPct = shieldPowerPct,
                    reactorMixturePct = reactorMixturePct,
                    isTerminalLanding = (targetBody != null && targetBody.canLandOnSurface && selectedPropulsion == PropulsionMode.Chemical && flightProgress >= 0.86f),
                    landingAltitudeKm = landingAltitudeKm,
                    descentVelocityMs = descentVelocityMs,
                    totalMassKg = currentTotalMassKg,
                    kineticEnergyJ = currentKineticEnergyJ,
                    potentialEnergyJ = currentPotentialEnergyJ,
                    momentumKgMs = currentMomentumKgMs,
                    localGravityMs2 = currentLocalGravityMs2,
                    atmosphericDragMs2 = currentAtmosphericDragMs2,
                    magneticFieldTesla = currentMagneticFieldTesla,
                    lorentzDeflectionPct = currentLorentzDeflectionPct,
                    isInertialCoast = isInertialCoast
                };

                cockpitManager.UpdateActiveCockpitTelemetry(in snapshot, isWarning, isCritical);
            }

            // Actualización de gráficos dinámicos (trayectoria, marcas, curvatura)
            DrawView();
        }

        private void HandleKeyboardShortcuts()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    if (isInspectingDashboard)
                    {
                        isInspectingDashboard = false;
                        if (cockpitManager != null) cockpitManager.LookForward();
                    }
                    else if (currentUIState == SimulationUIState.PreFlightChecklist)
                    {
                        currentUIState = SimulationUIState.MainMenu;
                    }
                    else if (currentUIState == SimulationUIState.InFlight)
                    {
                        currentUIState = SimulationUIState.Paused;
                        isPaused = true;
                    }
                    else if (currentUIState == SimulationUIState.Paused)
                    {
                        currentUIState = SimulationUIState.InFlight;
                        isPaused = false;
                    }
                }

                if (Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    if (currentUIState == SimulationUIState.InFlight)
                    {
                        currentUIState = SimulationUIState.Paused;
                        isPaused = true;
                    }
                    else if (currentUIState == SimulationUIState.Paused)
                    {
                        currentUIState = SimulationUIState.InFlight;
                        isPaused = false;
                    }
                }

                if (Keyboard.current.vKey.wasPressedThisFrame) TogglePerspective();
                if (Keyboard.current.hKey.wasPressedThisFrame)
                {
                    if (currentPerspective == ViewPerspective.CockpitPOV3D)
                        showFloatingExtraHUD = !showFloatingExtraHUD;
                    else
                        showHUD = !showHUD;
                }
                if (Keyboard.current.mKey.wasPressedThisFrame && currentPerspective == ViewPerspective.CockpitPOV3D && currentUIState == SimulationUIState.InFlight)
                {
                    if (cockpitManager != null) cockpitManager.ToggleMoveMode();
                }
                if (Keyboard.current.fKey.wasPressedThisFrame && currentPerspective == ViewPerspective.CockpitPOV3D && currentUIState == SimulationUIState.InFlight)
                {
                    if (cockpitManager != null) cockpitManager.ToggleDisembark();
                }
                if (Keyboard.current.pKey.wasPressedThisFrame && currentUIState == SimulationUIState.InFlight)
                {
                    isAutopilotEnabled = !isAutopilotEnabled;
                }
                // Control manual de rumbo y empuje cuando el piloto está sentado y el Piloto Automático está desactivado
                if (!isAutopilotEnabled && isFlying && !isPaused && (cockpitManager == null || !cockpitManager.IsFreeMoving))
                {
                    float steerYaw = 0f;
                    float steerPitch = 0f;
                    if (Keyboard.current.qKey.isPressed || Keyboard.current.leftArrowKey.isPressed) steerYaw -= 1f;
                    if (Keyboard.current.eKey.isPressed || Keyboard.current.rightArrowKey.isPressed) steerYaw += 1f;
                    if (Keyboard.current.upArrowKey.isPressed) steerPitch += 1f;
                    if (Keyboard.current.downArrowKey.isPressed) steerPitch -= 1f;
                    if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
                        manualThrottlePct = Mathf.Clamp(manualThrottlePct + 45f * Time.deltaTime, -100f, 180f);
                    if (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed)
                        manualThrottlePct = Mathf.Clamp(manualThrottlePct - 45f * Time.deltaTime, -100f, 180f);

                    ApplyManualSteer(steerYaw * 30f * Time.deltaTime, steerPitch * 24f * Time.deltaTime);
                }
                if ((Keyboard.current.iKey.wasPressedThisFrame || (Keyboard.current.dKey.wasPressedThisFrame && (cockpitManager == null || !cockpitManager.IsFreeMoving)))
                    && currentPerspective == ViewPerspective.CockpitPOV3D)
                {
                    isInspectingDashboard = !isInspectingDashboard;
                    if (cockpitManager != null)
                    {
                        if (isInspectingDashboard) cockpitManager.LookAtDashboard();
                        else cockpitManager.LookForward();
                    }
                }
                if (Keyboard.current.digit1Key.wasPressedThisFrame)
                {
                    selectedPropulsion = PropulsionMode.Chemical;
                    if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion);
                }
                if (Keyboard.current.digit2Key.wasPressedThisFrame)
                {
                    selectedPropulsion = PropulsionMode.Antimatter;
                    if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion);
                }
                if (Keyboard.current.digit3Key.wasPressedThisFrame)
                {
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion);
                }
                if (Keyboard.current.rKey.wasPressedThisFrame) ResetToEarth();
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                {
                    if (currentUIState == SimulationUIState.MainMenu) StartCustomSimulation();
                    else if (currentUIState == SimulationUIState.PreFlightChecklist) StartLaunchCountdown();
                    else if (!isFlying) StartFlight();
                }
            }

            HandleGamepadShortcuts();
        }

        private void HandleGamepadShortcuts()
        {
            GamepadVirtualCursor gvc = GamepadVirtualCursor.Instance;
            if (gvc != null)
            {
                gvc.SetMenuContext(currentUIState != SimulationUIState.InFlight);
            }

            Gamepad gp = Gamepad.current;
            if (gp == null) return;

            bool pointerActive = gvc != null && gvc.IsPointerActive;

            // B / Circulo: Volver, cerrar consola o pausar/reanudar (equivalente a ESC)
            if (gp.buttonEast.wasPressedThisFrame)
            {
                if (isInspectingDashboard)
                {
                    isInspectingDashboard = false;
                    if (cockpitManager != null) cockpitManager.LookForward();
                }
                else if (currentUIState == SimulationUIState.PreFlightChecklist)
                {
                    currentUIState = SimulationUIState.MainMenu;
                }
                else if (currentUIState == SimulationUIState.InFlight)
                {
                    currentUIState = SimulationUIState.Paused;
                    isPaused = true;
                }
                else if (currentUIState == SimulationUIState.Paused)
                {
                    currentUIState = SimulationUIState.InFlight;
                    isPaused = false;
                }
            }

            // Start / Options: Pausar / Reanudar vuelo (equivalente a Espacio)
            if (gp.startButton.wasPressedThisFrame)
            {
                if (currentUIState == SimulationUIState.InFlight)
                {
                    currentUIState = SimulationUIState.Paused;
                    isPaused = true;
                }
                else if (currentUIState == SimulationUIState.Paused)
                {
                    currentUIState = SimulationUIState.InFlight;
                    isPaused = false;
                }
                else if (currentUIState == SimulationUIState.MainMenu)
                {
                    StartCustomSimulation();
                }
                else if (currentUIState == SimulationUIState.PreFlightChecklist)
                {
                    StartLaunchCountdown();
                }
            }

            // Select / Share: Reiniciar mision en Tierra (equivalente a R)
            if (gp.selectButton.wasPressedThisFrame && currentUIState == SimulationUIState.InFlight)
            {
                ResetToEarth();
            }

            // X / Cuadrado: Alternar Cabina 3D <-> Mapa Tactico 2D (equivalente a V)
            if (gp.buttonWest.wasPressedThisFrame && currentUIState == SimulationUIState.InFlight)
            {
                TogglePerspective();
            }

            // Y / Triangulo: Salir a EVA / Subir a la Nave (equivalente a F)
            if (gp.buttonNorth.wasPressedThisFrame && currentPerspective == ViewPerspective.CockpitPOV3D && currentUIState == SimulationUIState.InFlight)
            {
                if (cockpitManager != null) cockpitManager.ToggleDisembark();
            }

            // L3 (clic stick izquierdo): Alternar caminar interior / piloto sentado (equivalente a M)
            if (gp.leftStickButton.wasPressedThisFrame && currentPerspective == ViewPerspective.CockpitPOV3D && currentUIState == SimulationUIState.InFlight)
            {
                if (cockpitManager != null) cockpitManager.ToggleMoveMode();
            }

            // R3 (clic stick derecho): Inspeccionar consola de cabina (equivalente a I)
            if (gp.rightStickButton.wasPressedThisFrame && currentPerspective == ViewPerspective.CockpitPOV3D && currentUIState == SimulationUIState.InFlight)
            {
                isInspectingDashboard = !isInspectingDashboard;
                if (cockpitManager != null)
                {
                    if (isInspectingDashboard) cockpitManager.LookAtDashboard();
                    else cockpitManager.LookForward();
                }
            }

            // Controles exclusivos de vuelo cuando el puntero virtual ("puntico") esta desactivado
            if (!pointerActive && currentUIState == SimulationUIState.InFlight)
            {
                // D-Pad Arriba: Alternar Piloto Automatico / Manual (equivalente a P)
                if (gp.dpad.up.wasPressedThisFrame)
                {
                    isAutopilotEnabled = !isAutopilotEnabled;
                }

                // D-Pad Izquierda / Derecha: Disminuir / Aumentar escala temporal
                if (gp.dpad.right.wasPressedThisFrame)
                {
                    timeWarpMultiplier = Math.Min(1e9, timeWarpMultiplier < 1.0 ? 1.0 : timeWarpMultiplier * 10.0);
                }
                else if (gp.dpad.left.wasPressedThisFrame)
                {
                    timeWarpMultiplier = Math.Max(0.1, timeWarpMultiplier <= 1.0 ? 0.1 : timeWarpMultiplier / 10.0);
                }

                // A / Cruz (sin puntero): Iniciar vuelo si aun no ha despegado
                if (gp.buttonSouth.wasPressedThisFrame && !isFlying)
                {
                    StartFlight();
                }

                // Direccion manual y empuje con Stick Izquierdo + RT/LB cuando el Piloto Automatico esta apagado
                if (!isAutopilotEnabled && isFlying && !isPaused && (cockpitManager == null || !cockpitManager.IsFreeMoving))
                {
                    Vector2 lStick = gvc != null ? gvc.ReadLeftStickFiltered() : Vector2.zero;
                    if (lStick.sqrMagnitude > 0.001f)
                    {
                        ApplyManualSteer(lStick.x * 32f * Time.deltaTime, lStick.y * 26f * Time.deltaTime);
                    }
                    if (gp.rightTrigger.ReadValue() > 0.25f)
                    {
                        manualThrottlePct = Mathf.Clamp(manualThrottlePct + 50f * gp.rightTrigger.ReadValue() * Time.deltaTime, -100f, 180f);
                    }
                    if (gp.leftShoulder.isPressed)
                    {
                        manualThrottlePct = Mathf.Clamp(manualThrottlePct - 50f * Time.deltaTime, -100f, 180f);
                    }
                }
            }
        }

        /// <summary>
        /// Alterna fluidamente entre la vista en primera persona dentro de la cabina 3D (POV)
        /// y el mapa orbital táctico 2D para planificación astrodinámica.
        /// </summary>
        public void TogglePerspective()
        {
            currentPerspective = (currentPerspective == ViewPerspective.CockpitPOV3D)
                ? ViewPerspective.TacticalMap2D
                : ViewPerspective.CockpitPOV3D;
            ApplyPerspective();
        }

        /// <summary>
        /// Aplica la configuración de cámara y visuales requerida para la perspectiva actual.
        /// </summary>
        public void ApplyPerspective()
        {
            if (currentPerspective == ViewPerspective.CockpitPOV3D)
            {
                if (cosmos2DRoot != null) cosmos2DRoot.SetActive(false);
                if (spaceCamera != null) spaceCamera.enabled = false;
                if (cockpitManager != null)
                {
                    cockpitManager.gameObject.SetActive(true);
                    cockpitManager.EnableCockpitPOV();
                    cockpitManager.SetCockpitMode(selectedPropulsion);
                }
            }
            else
            {
                if (cockpitManager != null)
                {
                    cockpitManager.DisableCockpitPOV();
                    cockpitManager.gameObject.SetActive(false);
                }
                if (cosmos2DRoot != null) cosmos2DRoot.SetActive(true);
                if (Camera.main != null)
                {
                    Camera.main.backgroundColor = new Color(0.004f, 0.005f, 0.010f);
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                }
                if (spaceCamera != null)
                {
                    spaceCamera.enabled = true;
                    spaceCamera.CenterOnPosition(new Vector3(0f, 0f, -10f), 32.0f);
                }
            }
        }

        /// <summary>
        /// Aplica la configuración completa de una de las 5 misiones precalibradas sobre la nave y los sistemas.
        /// </summary>
        private int FindDestinationIndex(string keyword, int fallbackIndex = 0)
        {
            if (celestialBodies == null || celestialBodies.Count == 0) return fallbackIndex;
            string kw = keyword.ToLower();
            for (int i = 0; i < celestialBodies.Count; i++)
            {
                if (celestialBodies[i] != null && celestialBodies[i].bodyName.ToLower().Contains(kw))
                    return i;
            }
            return Mathf.Clamp(fallbackIndex, 0, celestialBodies.Count - 1);
        }

        public void ApplyPresetConfiguration(int presetNumber)
        {
            isPresetMissionActive = true;
            defaultISMDeflectorForPreset = false;
            switch (presetNumber)
            {
                // ======================== PROPULSIÓN QUÍMICA (4 MISIONES SEGURAS) ========================
                case 1: // Química 1: Tierra -> Luna (Referencia Comparativa)
                    selectedPropulsion = PropulsionMode.Chemical;
                    selectedDestinationIndex = FindDestinationIndex("Luna", 3);
                    shipConfig.rocketType = RocketArchitecture.ChemicalRocket;
                    shipConfig.fuelType = FuelType.ChemicalCriogenic;
                    shipConfig.thermalProtection = ThermalProtectionSystem.CeramicTiles_25mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                    shipConfig.shieldThickness = ShieldThickness.Reinforced_5cm;
                    shipConfig.fuelLoadingPercentage = 115f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    break;
                case 2: // Química 2: Tierra -> Venus
                    selectedPropulsion = PropulsionMode.Chemical;
                    selectedDestinationIndex = FindDestinationIndex("Venus", 2);
                    shipConfig.rocketType = RocketArchitecture.ChemicalRocket;
                    shipConfig.fuelType = FuelType.ChemicalCriogenic;
                    shipConfig.thermalProtection = ThermalProtectionSystem.PICAX_Ablative_50mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                    shipConfig.shieldThickness = ShieldThickness.Reinforced_5cm;
                    shipConfig.fuelLoadingPercentage = 120f;
                    shipConfig.routeProfile = RouteProfile.HohmannElliptic;
                    break;
                case 3: // Química 3: Tierra -> Marte
                    selectedPropulsion = PropulsionMode.Chemical;
                    selectedDestinationIndex = FindDestinationIndex("Marte", 4);
                    shipConfig.rocketType = RocketArchitecture.ChemicalRocket;
                    shipConfig.fuelType = FuelType.ChemicalCriogenic;
                    shipConfig.thermalProtection = ThermalProtectionSystem.PICAX_Ablative_50mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 120f;
                    shipConfig.routeProfile = RouteProfile.HohmannElliptic;
                    break;
                case 4: // Química 4: Tierra -> Cinturón de Asteroides (Ceres)
                    selectedPropulsion = PropulsionMode.Chemical;
                    selectedDestinationIndex = FindDestinationIndex("Ceres", 5);
                    shipConfig.rocketType = RocketArchitecture.ChemicalRocket;
                    shipConfig.fuelType = FuelType.ChemicalCriogenic;
                    shipConfig.thermalProtection = ThermalProtectionSystem.PICAX_Ablative_50mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 120f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;

                // ======================== ANTIMATERIA RELATIVISTA (4 MISIONES SEGURAS) ========================
                case 5: // Antimateria 1: Tierra -> Luna (Referencia Comparativa Relativista)
                    selectedPropulsion = PropulsionMode.Antimatter;
                    selectedDestinationIndex = FindDestinationIndex("Luna", 3);
                    shipConfig.rocketType = RocketArchitecture.AntimatterRocket;
                    shipConfig.fuelType = FuelType.AntimatterPlasma;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 120f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 6: // Antimateria 2: Tierra -> Júpiter
                    selectedPropulsion = PropulsionMode.Antimatter;
                    selectedDestinationIndex = FindDestinationIndex("Júpiter", 6);
                    shipConfig.rocketType = RocketArchitecture.AntimatterRocket;
                    shipConfig.fuelType = FuelType.AntimatterPlasma;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 120f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 7: // Antimateria 3: Tierra -> Saturno (Anillos 3D)
                    selectedPropulsion = PropulsionMode.Antimatter;
                    selectedDestinationIndex = FindDestinationIndex("Saturno", 7);
                    shipConfig.rocketType = RocketArchitecture.AntimatterRocket;
                    shipConfig.fuelType = FuelType.AntimatterPlasma;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 125f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 8: // Antimateria 4: Tierra -> Urano
                    selectedPropulsion = PropulsionMode.Antimatter;
                    selectedDestinationIndex = FindDestinationIndex("Urano", 8);
                    shipConfig.rocketType = RocketArchitecture.AntimatterRocket;
                    shipConfig.fuelType = FuelType.AntimatterPlasma;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 125f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;

                // ======================== CURVATURA ALCUBIERRE WARP (4 MISIONES SEGURAS) ========================
                case 9: // Alcubierre 1: Tierra -> Luna (Referencia Comparativa Warp 10c)
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    selectedDestinationIndex = FindDestinationIndex("Luna", 3);
                    shipConfig.rocketType = RocketArchitecture.WarpDriveShip;
                    shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 100f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 10: // Alcubierre 2: Tierra -> Neptuno
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    selectedDestinationIndex = FindDestinationIndex("Neptuno", 9);
                    shipConfig.rocketType = RocketArchitecture.WarpDriveShip;
                    shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 100f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 11: // Alcubierre 3: Tierra -> Próxima Centauri (4.24 ly)
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    selectedDestinationIndex = FindDestinationIndex("Próxima", 14);
                    shipConfig.rocketType = RocketArchitecture.WarpDriveShip;
                    shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 100f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
                case 12: // Alcubierre 4: Tierra -> Centro Galáctico (Sagitario A* — 26,670 ly)
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    selectedDestinationIndex = FindDestinationIndex("Sagitario", 17);
                    shipConfig.rocketType = RocketArchitecture.WarpDriveShip;
                    shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.fuelLoadingPercentage = 100f;
                    shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                    defaultISMDeflectorForPreset = true;
                    break;
            }

            SetDestination(selectedDestinationIndex);
            if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion);
        }

        /// <summary>
        /// Carga y prepara una de las 5 simulaciones precalibradas dando paso al protocolo de verificación pre-vuelo.
        /// </summary>
        public void LoadPresetSimulation(int presetNumber)
        {
            ApplyPresetConfiguration(presetNumber);
            currentPerspective = ViewPerspective.CockpitPOV3D;
            ApplyPerspective();
            OpenPreFlightChecklist();
        }

        /// <summary>
        /// Prepara la simulación personalizada y abre el protocolo de verificación pre-vuelo.
        /// </summary>
        public void StartCustomSimulation()
        {
            SetDestination(selectedDestinationIndex);
            currentPerspective = ViewPerspective.CockpitPOV3D;
            if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion);
            ApplyPerspective();
            OpenPreFlightChecklist();
        }

        /// <summary>
        /// Abre el modal interactivo de lista de comprobación de subsistemas previo al despegue.
        /// </summary>
        public void OpenPreFlightChecklist()
        {
            currentUIState = SimulationUIState.PreFlightChecklist;
            for (int i = 0; i < preFlightChecks.Length; i++)
            {
                preFlightChecks[i] = false;
            }
            launchCountdownTimer = -1f;
            launchBannerFadeTimer = 0f;
            isInspectingDashboard = false;
        }

        /// <summary>
        /// Inicia la cuenta regresiva cinemática de despegue (T-3, T-2, T-1, ¡IGNICIÓN!).
        /// </summary>
        public void StartLaunchCountdown()
        {
            currentUIState = SimulationUIState.InFlight;
            currentPerspective = ViewPerspective.CockpitPOV3D;
            ApplyPerspective();
            isPaused = false;
            isFlying = false;
            flightProgress = 0f;
            launchCountdownTimer = LaunchCountdownDuration;
            launchBannerFadeTimer = 0f;
            isInspectingDashboard = false;
            if (cockpitManager != null)
            {
                cockpitManager.LookForward();
                cockpitManager.TriggerCatastropheShake(true, 0.25f);
            }
        }

        /// <summary>
        /// Obtiene la duración física real del viaje en segundos medidos en la Tierra (escala 1x = tiempo real).
        /// </summary>
        public double GetPhysicalTotalDurationSeconds()
        {
            if (targetBody == null) return 1.0;
            FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage);
            return Math.Max(0.01, calc.travelTimeEarthSeconds);
        }

        public float GetMissionBaseDurationSeconds()
        {
            return (float)GetPhysicalTotalDurationSeconds();
        }

        public string GetPhysicalFlightTimeDescription(PropulsionMode mode, double distanceKm)
        {
            if (distanceKm <= 0.0) return "0 s (En órbita terrestre)";

            switch (mode)
            {
                case PropulsionMode.Chemical:
                    // v ~ 17 km/s (escape hiperbólico estándar)
                    double tSec = distanceKm / 17.0;
                    if (tSec < 86400.0) return $"{tSec / 3600.0:F1} horas ({tSec / 86400.0:F2} días)";
                    if (tSec < 86400.0 * 365.25) return $"{tSec / 86400.0:F1} días ({(tSec / 86400.0 / 30.437):F1} meses)";
                    double years = tSec / (86400.0 * 365.25);
                    if (years > 1000.0)
                        return $"~{years:N0} AÑOS (VUELO GENERACIONAL - Inviable biológicamente sin estasis)";
                    return $"{years:F1} años terrestres a 17 km/s";

                case PropulsionMode.Antimatter:
                    // v = 0.50c = 149.896 km/s
                    double vAnti = 0.50 * SpaceConstants.SpeedOfLight_kms;
                    double tAntiSec = distanceKm / vAnti;
                    double gamma = 1.0 / Math.Sqrt(1.0 - 0.25); // 1.1547
                    double tShipSec = tAntiSec / gamma;
                    if (tAntiSec < 86400.0) return $"{tAntiSec / 3600.0:F1} horas";
                    if (tAntiSec < 86400.0 * 365.25) return $"{tAntiSec / 86400.0:F1} días (Tierra) | {tShipSec / 86400.0:F1} días (Tripulación tau)";
                    double yEarth = tAntiSec / (86400.0 * 365.25);
                    double yShip = tShipSec / (86400.0 * 365.25);
                    return $"{yEarth:F1} años (Tierra) | {yShip:F1} años (Tripulación tau, dilatación gamma = 1.15)";

                case PropulsionMode.WarpDrive:
                    // v = 10c = 2.997.924 km/s
                    double vWarp = 10.0 * SpaceConstants.SpeedOfLight_kms;
                    double tWarpSec = distanceKm / vWarp;
                    if (tWarpSec < 86400.0) return $"{tWarpSec / 3600.0:F1} horas ({tWarpSec / 60.0:F1} minutos)";
                    if (tWarpSec < 86400.0 * 365.25) return $"{tWarpSec / 86400.0:F1} días (Tiempo Tierra y Tripulación idénticos por curvatura métrica pura)";
                    double yWarp = tWarpSec / (86400.0 * 365.25);
                    return $"{yWarp:F1} años (Métrica Warp 10c, 0.00g inercial puro)";
            }
            return "";
        }

        public void SetDestinationByName(string keyword)
        {
            if (celestialBodies == null) return;
            for (int i = 0; i < celestialBodies.Count; i++)
            {
                if (celestialBodies[i].bodyName.ToLower().Contains(keyword.ToLower()))
                {
                    SetDestination(i);
                    return;
                }
            }
        }

        /// <summary>
        /// Ajusta manualmente el ángulo de rumbo y cabeceo, consumiendo propelente de control RCS.
        /// </summary>
        public void ApplyManualSteer(float deltaYawDeg, float deltaPitchDeg)
        {
            if (Mathf.Abs(deltaYawDeg) < 0.0001f && Mathf.Abs(deltaPitchDeg) < 0.0001f) return;
            courseDeviationDeg = Mathf.Clamp(courseDeviationDeg + deltaYawDeg, -60f, 60f);
            pitchDeviationDeg = Mathf.Clamp(pitchDeviationDeg + deltaPitchDeg, -45f, 45f);

            if ((selectedPropulsion == PropulsionMode.Chemical || selectedPropulsion == PropulsionMode.Antimatter) && currentRemainingFuelKg > 0.0)
            {
                double rcsBurn = Math.Max(0.2, currentRemainingFuelKg * 0.0003) * (Mathf.Abs(deltaYawDeg) + Mathf.Abs(deltaPitchDeg));
                extraManualFuelBurnKg += rcsBurn;
            }
        }

        /// <summary>
        /// Aplica las leyes físicas y matemáticas de evolución del sistema durante el vuelo.
        /// </summary>
        public void Simulate()
        {
            if (targetBody == null) return;

            double totalDistance = targetBody.distanceFromEarthKm;
            double effectiveDryMass = shipConfig.GetTotalDryMassKg();
            FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, totalDistance, effectiveDryMass, shipConfig.fuelLoadingPercentage);

            // Avance temporal físico estricto: 1x = 1 segundo real por segundo (entre más distancia/lento, más se demora)
            double totalEarthTime = Math.Max(0.01, calc.travelTimeEarthSeconds);
            double dtEarth = (double)Time.deltaTime * Math.Max(0.0, timeWarpMultiplier);
            double dtVis = Math.Min((double)Time.deltaTime, 0.1);

            double totalLoadedFuelKg = (selectedPropulsion == PropulsionMode.Chemical || selectedPropulsion == PropulsionMode.Antimatter)
                ? calc.fuelMassKg * (shipConfig.fuelLoadingPercentage / 100.0)
                : 0.0;
            bool fuelExhausted = (selectedPropulsion != PropulsionMode.WarpDrive) && (currentRemainingFuelKg <= 0.001);
            currentTotalMassKg = effectiveDryMass + Math.Max(0.0, currentRemainingFuelKg);

            // 1. GRAVEDAD NEWTONIANA REAL Y ARRASTRE ATMOSFÉRICO SEGÚN MASA DEL CUERPO DOMINANTE
            double domMassKg = SpaceConstants.SolarMassKg;
            double domRadiusKm = 696340.0;
            double localAltKm = 1e6;
            bool domHasAtm = false;
            double domSurfaceDensity = 0.0;
            double domScaleHeight = 8.5;

            if (flightProgress < 0.14f && earthBody != null)
            {
                domMassKg = earthBody.massKg;
                domRadiusKm = earthBody.realRadiusKm;
                // Antimateria y Alcubierre inician en órbita baja/profunda (sin aire denso); Química despega desde superficie (h = 0 km)
                localAltKm = (selectedPropulsion == PropulsionMode.Chemical)
                    ? currentDistanceCoveredKm
                    : (420.0 + currentDistanceCoveredKm);
                domHasAtm = earthBody.hasAtmosphere;
                domSurfaceDensity = earthBody.surfaceAirDensityKgM3;
                domScaleHeight = earthBody.atmosphereScaleHeightKm;
            }
            else if (flightProgress > 0.85f && targetBody != null)
            {
                domMassKg = targetBody.massKg;
                domRadiusKm = targetBody.realRadiusKm;
                localAltKm = Math.Max(0.0, totalDistance - currentDistanceCoveredKm);
                domHasAtm = targetBody.hasAtmosphere;
                domSurfaceDensity = targetBody.surfaceAirDensityKgM3;
                domScaleHeight = targetBody.atmosphereScaleHeightKm;
            }
            else
            {
                // Espacio interplanetario / interestelar: gravedad heliocéntrica (o galáctica)
                domMassKg = (sunBody != null) ? sunBody.massKg : SpaceConstants.SolarMassKg;
                domRadiusKm = 696340.0;
                localAltKm = Math.Max(SpaceConstants.KmPerAU * 0.2, currentDistanceCoveredKm + SpaceConstants.KmPerAU);
            }

            double rFromCenterKm = domRadiusKm + Math.Max(0.0, localAltKm);
            currentLocalGravityMs2 = PropulsionPhysics.ComputeGravitationalAccelMs2(domMassKg, rFromCenterKm);
            currentAtmosphericDragMs2 = domHasAtm
                ? PropulsionPhysics.ComputeAtmosphericDragMs2(localAltKm, currentVelocityKms, currentTotalMassKg, domSurfaceDensity, domScaleHeight)
                : 0.0;

            // 2. DINÁMICA NEWTONIANA / RELATIVISTA REAL (1ª Y 2ª LEY DE NEWTON + INERCIA EN VACÍO)
            float mixtureFactor = Mathf.Clamp(reactorMixturePct / 100f, 0.70f, 1.30f);
            float headingProjection = 1.0f;
            float appliedThrottleFrac = 0f;
            bool isSolidLandingTarget = targetBody != null && targetBody.canLandOnSurface;

            if (isAutopilotEnabled)
            {
                manualThrottlePct = Mathf.Lerp(manualThrottlePct, 100f, Time.deltaTime * 4f);
                // Corrección activa de curso y reformación orbital automática (consume propelente)
                float yawStep = Mathf.Min(Mathf.Abs(courseDeviationDeg), 26f * Time.deltaTime);
                float pitchStep = Mathf.Min(Mathf.Abs(pitchDeviationDeg), 22f * Time.deltaTime);
                if (yawStep > 0.01f || pitchStep > 0.01f)
                {
                    courseDeviationDeg -= Mathf.Sign(courseDeviationDeg) * yawStep;
                    pitchDeviationDeg -= Mathf.Sign(pitchDeviationDeg) * pitchStep;
                    if (totalLoadedFuelKg > 0.0 && !fuelExhausted)
                    {
                        extraManualFuelBurnKg += calc.fuelMassKg * 0.0025 * ((yawStep + pitchStep) / 10.0);
                    }
                }
                else
                {
                    courseDeviationDeg = 0f;
                    pitchDeviationDeg = 0f;
                }
                if (lateralDriftKm > 0.0 && !fuelExhausted)
                {
                    double driftRecovered = Math.Min(lateralDriftKm, totalDistance * 0.025 * Time.deltaTime);
                    lateralDriftKm -= driftRecovered;
                }
                if (!fuelExhausted)
                {
                    manualOrbitalOffset2D = Vector3.Lerp(manualOrbitalOffset2D, Vector3.zero, Time.deltaTime * 1.8f);
                }

                // Perfil de velocidad objetivo del Piloto Automático (aceleración inicial -> crucero -> frenado gravitacional terminal)
                double targetSpeedKms = calc.maxVelocityKms * Mathf.Lerp(0.85f, 1.18f, (mixtureFactor - 0.70f) / 0.60f);
                if (isSolidLandingTarget && flightProgress >= 0.86f && !fuelExhausted)
                {
                    float landT = Mathf.InverseLerp(0.86f, 1.0f, flightProgress);
                    targetSpeedKms = Math.Max(0.08, calc.maxVelocityKms * (1.0 - 0.88 * Math.Pow(landT, 0.75)));
                }

                if (fuelExhausted && selectedPropulsion != PropulsionMode.WarpDrive)
                {
                    // Sin combustible: 1ª Ley de Newton — la nave sigue por inercia en el espacio (sólo frena si hay atmósfera/gravedad)
                    appliedThrottleFrac = 0f;
                    isInertialCoast = true;
                }
                else
                {
                    double speedErr = targetSpeedKms - currentVelocityKms;
                    double accelRate = Math.Max(calc.maxVelocityKms * 0.65, 2.0);
                    double deltaV = Math.Sign(speedErr) * Math.Min(Math.Abs(speedErr), accelRate * dtVis);
                    currentVelocityKms = Math.Max(0.0, currentVelocityKms + deltaV);
                    appliedThrottleFrac = Math.Abs(speedErr) > calc.maxVelocityKms * 0.02 ? 1.0f : (selectedPropulsion == PropulsionMode.WarpDrive ? 1.0f : 0.15f);
                    isInertialCoast = (selectedPropulsion != PropulsionMode.WarpDrive) && (Math.Abs(speedErr) <= calc.maxVelocityKms * 0.02) && (flightProgress > 0.12f && flightProgress < 0.86f);
                }
            }
            else
            {
                // MODO MANUAL: Empuje [-100% Retrofreno .. 0% Inercia Pura .. +180% Sobreempuje]
                appliedThrottleFrac = (fuelExhausted && selectedPropulsion != PropulsionMode.WarpDrive)
                    ? 0f
                    : (manualThrottlePct / 100f) * Mathf.Lerp(0.78f, 1.26f, (mixtureFactor - 0.70f) / 0.60f);

                headingProjection = Mathf.Clamp(Mathf.Cos(courseDeviationDeg * Mathf.Deg2Rad) * Mathf.Cos(pitchDeviationDeg * Mathf.Deg2Rad), -0.35f, 1.0f);

                // Relación de masa instantánea (Tsiolkovsky: al quemar combustible la nave se aligera y acelera más con el mismo empuje)
                double initialTotalMass = effectiveDryMass + Math.Max(0.0, totalLoadedFuelKg);
                double massLighteningBoost = Math.Min(2.2, initialTotalMass / Math.Max(100.0, currentTotalMassKg));

                if (selectedPropulsion == PropulsionMode.WarpDrive)
                {
                    // En Alcubierre: si throttle == 0, la burbuja colapsa suavemente a subluminal; positivo/negativo modula factor Warp
                    if (Mathf.Abs(manualThrottlePct) < 1.5f)
                    {
                        // Conserva deriva orbital subluminal inercial (~7.8 km/s) si se apaga el campo métrico
                        double subluminalOrbitKms = Math.Min(Math.Abs(currentVelocityKms), 7.8);
                        currentVelocityKms = Mathf.Lerp((float)currentVelocityKms, (float)subluminalOrbitKms, (float)(dtVis * 2.5));
                        isInertialCoast = true;
                    }
                    else
                    {
                        double warpAccelKmsPerSec = calc.maxVelocityKms * 0.55 * appliedThrottleFrac;
                        currentVelocityKms = Math.Clamp(currentVelocityKms + warpAccelKmsPerSec * dtVis, 0.0, calc.maxVelocityKms * 1.8);
                        isInertialCoast = false;
                    }
                }
                else
                {
                    // Física Mecánica Tradicional + Relativista: a_net = a_motor - a_drag - a_grav
                    // Si throttle == 0% en el espacio vacío (drag == 0), la velocidad SE MANTIENE CONSTANTE por inercia!
                    double maxAccelKmsPerSec = Math.Max(calc.maxVelocityKms * 0.42, 0.8) * massLighteningBoost;
                    double motorAccelKmsPerSec = maxAccelKmsPerSec * appliedThrottleFrac;

                    // Fricción atmosférica real (sólo en atmósfera densa, p. ej. Tierra < 100 km) y tirón gravitacional radial
                    double dragDecelKmsPerSec = (currentAtmosphericDragMs2 / 1000.0) * (currentVelocityKms >= 0.0 ? 1.0 : -1.0) * Math.Min(12.0, 1.0 + Math.Log10(1.0 + timeWarpMultiplier));
                    double gravAxialKmsPerSec = (flightProgress < 0.12f ? (currentLocalGravityMs2 / 1000.0) : (flightProgress > 0.86f ? -(currentLocalGravityMs2 / 1000.0) : 0.0));

                    double nextV = currentVelocityKms + (motorAccelKmsPerSec - dragDecelKmsPerSec - gravAxialKmsPerSec) * dtVis;
                    // Si la nave está en atmósfera y frena hasta 0, se queda estacionaria en 0 (no rebota hacia atrás por drag)
                    if (Mathf.Abs(manualThrottlePct) < 1.5f && currentAtmosphericDragMs2 > 0.01 && nextV < 0.0)
                    {
                        nextV = 0.0;
                    }
                    double maxCap = (selectedPropulsion == PropulsionMode.Antimatter)
                        ? SpaceConstants.SpeedOfLight_kms * 0.85
                        : calc.maxVelocityKms * 2.4;
                    currentVelocityKms = Math.Clamp(nextV, 0.0, maxCap);
                    isInertialCoast = (Math.Abs(appliedThrottleFrac) < 0.02f) && (currentAtmosphericDragMs2 < 0.001) && (currentVelocityKms > 0.01);
                }

                // Acumulación real de deriva lateral y reformación orbital 2D si el piloto desvía el rumbo
                float offAxisAngleRad = Mathf.Deg2Rad * Mathf.Min(85f, Mathf.Sqrt(courseDeviationDeg * courseDeviationDeg + pitchDeviationDeg * pitchDeviationDeg));
                if (offAxisAngleRad > 0.015f && currentVelocityKms > 0.01)
                {
                    lateralDriftKm += currentVelocityKms * Mathf.Sin(offAxisAngleRad) * dtEarth * 0.35;
                    Vector3 startRef = (departureOriginPos != Vector3.zero) ? departureOriginPos : (earthBody != null ? earthBody.transform.position : Vector3.zero);
                    Vector3 forward2D = (targetBody.transform.position - startRef).normalized;
                    Vector3 perp2D = new Vector3(-forward2D.y, forward2D.x, 0f);
                    float yawSign = Mathf.Sign(courseDeviationDeg == 0f ? 1f : courseDeviationDeg);
                    float visualSpeedNorm = Mathf.Clamp((float)(currentVelocityKms / Math.Max(1.0, calc.maxVelocityKms)), 0.05f, 2.0f);
                    manualOrbitalOffset2D += perp2D * (yawSign * Mathf.Sin(offAxisAngleRad) * visualSpeedNorm * Time.deltaTime * 1.35f);
                    manualOrbitalOffset2D = Vector3.ClampMagnitude(manualOrbitalOffset2D, 14.0f);
                }
            }

            // Evaluación física de Alunizaje / Aterrizaje Terminal (86% -> 100% en cuerpos sólidos con cohete químico)
            if (isSolidLandingTarget && flightProgress >= 0.86f)
            {
                float landT = Mathf.InverseLerp(0.86f, 1.0f, flightProgress);
                landingAltitudeKm = Math.Max(0.0, (1.0 - landT) * 120.0);
                double bodySurfaceG = targetBody.surfaceGravityMs2;
                double orbitalRefMs = Math.Sqrt(2.0 * bodySurfaceG * Math.Max(1000.0, landingAltitudeKm * 1000.0));
                if (isAutopilotEnabled && !fuelExhausted)
                {
                    descentVelocityMs = Mathf.Lerp((float)Math.Min(1600.0, orbitalRefMs), 2.4f, Mathf.Pow(landT, 0.78f));
                }
                else
                {
                    // En manual, frenar en descenso requiere retroempuje (manualThrottlePct < -25% o > 55% en retroorientación)
                    float retroEffort = fuelExhausted ? 0f : Mathf.Clamp01(Mathf.Abs(manualThrottlePct) / 80f);
                    double unbrakedSpeed = Math.Max(45.0, Math.Min(1600.0, orbitalRefMs * 0.55));
                    double idealSpeed = Mathf.Lerp((float)Math.Min(1600.0, orbitalRefMs), 2.8f, Mathf.Pow(landT, 0.78f));
                    descentVelocityMs = Mathf.Lerp((float)unbrakedSpeed, (float)idealSpeed, retroEffort);
                }
            }
            else
            {
                landingAltitudeKm = isSolidLandingTarget ? 120.0 : 420.0;
                descentVelocityMs = 0.0;
            }

            // 3. INTEGRACIÓN DE DISTANCIA, RELOJ TERRESTRE Y TIEMPO PROPIO RELATIVISTA (EINSTEIN dtau = dt / gamma(v))
            currentVelocityFractionC = (selectedPropulsion == PropulsionMode.WarpDrive)
                ? (Math.Abs(currentVelocityKms) / SpaceConstants.SpeedOfLight_kms)
                : Math.Min(0.999999, Math.Abs(currentVelocityKms) / SpaceConstants.SpeedOfLight_kms);
            currentLorentzGamma = (selectedPropulsion == PropulsionMode.WarpDrive)
                ? 1.0
                : PropulsionPhysics.ComputeLorentzGamma(currentVelocityKms);

            if (isRewinding)
            {
                double rewindDist = Math.Max(calc.maxVelocityKms, currentVelocityKms) * dtEarth;
                currentDistanceCoveredKm = Math.Max(0.0, currentDistanceCoveredKm - rewindDist);
                flightElapsedTimeEarth = Math.Max(0.0, flightElapsedTimeEarth - dtEarth);
                flightElapsedTimeShip = Math.Max(0.0, flightElapsedTimeShip - dtEarth / Math.Max(1.0, currentLorentzGamma));
                if (currentDistanceCoveredKm <= 0.0)
                {
                    currentDistanceCoveredKm = 0.0;
                    flightElapsedTimeEarth = 0.0;
                    flightElapsedTimeShip = 0.0;
                    isRewinding = false;
                }
            }
            else
            {
                double dDistKm = currentVelocityKms * headingProjection * dtEarth;
                currentDistanceCoveredKm = Math.Max(0.0, currentDistanceCoveredKm + dDistKm);
                flightElapsedTimeEarth += dtEarth;
                flightElapsedTimeShip += dtEarth / Math.Max(1.0, currentLorentzGamma);

                if (currentDistanceCoveredKm >= totalDistance)
                {
                    currentDistanceCoveredKm = totalDistance;
                    flightProgress = 1.0f;
                    isFlying = false;
                    landingAltitudeKm = 0.0;
                    if (isSolidLandingTarget && (!isAutopilotEnabled || fuelExhausted) && descentVelocityMs > 22.0)
                    {
                        survivalSystem.TriggerLandingCrash(descentVelocityMs, targetBody.bodyName);
                        flightStatus = $"💥 IMPACTO EN ALUNIZAJE/ATERRIZAJE EN {targetBody.bodyName.ToUpper()} ({descentVelocityMs:F1} m/s)!";
                    }
                    else if (isSolidLandingTarget)
                    {
                        flightStatus = $"¡ATERRIZAJE EXITOSO EN LA SUPERFICIE DE {targetBody?.bodyName.ToUpper()} ({descentVelocityMs:F1} m/s)!";
                        isMissionSuccessModalOpen = true;
                    }
                    else
                    {
                        flightStatus = $"¡INSERCIÓN ORBITAL CIENTÍFICA ESTABLE EN {targetBody?.bodyName.ToUpper()}!";
                        isMissionSuccessModalOpen = true;
                    }
                    Debug.Log($"[VIAJE COMPLETADO] {flightStatus}");
                }
            }

            flightProgress = Mathf.Clamp01((float)(currentDistanceCoveredKm / Math.Max(1.0, totalDistance)));
            currentRemainingDistanceKm = Math.Max(0.0, totalDistance - currentDistanceCoveredKm) + lateralDriftKm;

            // Fuerza G real sentida por la tripulación: 0.0 g en vuelo inercial puro o burbuja Alcubierre
            if (selectedPropulsion == PropulsionMode.WarpDrive)
            {
                currentGForce = 0.0;
            }
            else if (isInertialCoast || Math.Abs(appliedThrottleFrac) < 0.01f)
            {
                currentGForce = (currentAtmosphericDragMs2 / SpaceConstants.StandardGravity);
            }
            else
            {
                currentGForce = Math.Abs(calc.feltGForce * appliedThrottleFrac) + (currentAtmosphericDragMs2 / SpaceConstants.StandardGravity);
            }

            // 4. ENERGÍA CINÉTICA (Ek), POTENCIAL GRAVITACIONAL (Ug), MOMENTO (p) Y CAMPO ELECTROMAGNÉTICO (B)
            currentKineticEnergyJ = PropulsionPhysics.ComputeKineticEnergyJoules(currentTotalMassKg, currentVelocityKms, selectedPropulsion == PropulsionMode.Antimatter);
            currentPotentialEnergyJ = PropulsionPhysics.ComputeGravitationalPotentialJoules(currentTotalMassKg, domMassKg, rFromCenterKm);
            currentMomentumKgMs = PropulsionPhysics.ComputeRelativisticMomentum(currentTotalMassKg, currentVelocityKms, selectedPropulsion == PropulsionMode.Antimatter);
            double baseB = (selectedPropulsion == PropulsionMode.Antimatter) ? 12.4 : (selectedPropulsion == PropulsionMode.WarpDrive ? 8.5 : 4.0);
            currentMagneticFieldTesla = survivalSystem.isISMDeflectorActive ? baseB * Mathf.Clamp(shieldPowerPct / 100f, 0f, 1.5f) : 0.0;
            currentLorentzDeflectionPct = survivalSystem.isISMDeflectorActive
                ? PropulsionPhysics.ComputeLorentzDeflectionEfficiency(currentVelocityKms, currentMagneticFieldTesla) * 100f
                : 0f;

            if (isFlying)
            {
                string modeTag = isAutopilotEnabled ? "Auto" : (isInertialCoast ? "Inercia 0%" : $"Manual {manualThrottlePct:+0;-0;0}%");
                string descTag = (isSolidLandingTarget && flightProgress >= 0.86f) ? $" | Alt {landingAltitudeKm:N1} km, Desc {descentVelocityMs:F0} m/s" : "";
                flightStatus = $"En tránsito ({modeTag}) hacia {targetBody.bodyName}... ({(flightProgress * 100f):F1}%){descTag}";
            }

            if (selectedPropulsion == PropulsionMode.Chemical || selectedPropulsion == PropulsionMode.Antimatter)
            {
                // Consumo real de propelente proporcional al empuje activo (en inercia 0% NO se consume propelente!)
                float absThrottle = Mathf.Abs(appliedThrottleFrac);
                if (absThrottle > 0.02f && !fuelExhausted)
                {
                    double baseBurnRate = calc.fuelMassKg / totalEarthTime;
                    double penalty = absThrottle > 1.02f ? (absThrottle * absThrottle) : absThrottle;
                    extraManualFuelBurnKg += baseBurnRate * penalty * dtEarth * 0.45;
                }
                if (isSolidLandingTarget && isAutopilotEnabled && flightProgress >= 0.86f && !fuelExhausted)
                {
                    double retroRate = (calc.fuelMassKg / totalEarthTime) * 0.35;
                    extraManualFuelBurnKg += retroRate * dtEarth;
                }
                double consumedTripFuelKg = calc.fuelMassKg * Mathf.Clamp01(flightProgress) * 0.55 + extraManualFuelBurnKg;
                currentRemainingFuelKg = Math.Max(0.0, totalLoadedFuelKg - consumedTripFuelKg);
                fuelExhausted = currentRemainingFuelKg <= 0.001;
            }
            else
            {
                currentRemainingFuelKg = 0.0; // Warp no gasta masa de reacción
            }

            // 5. POSICIÓN 2D + PERTURBACIÓN GRAVITACIONAL REAL DE CUERPOS MASIVOS Y REFORMACIÓN ORBITAL
            if (spaceshipObj != null && earthBody != null)
            {
                Vector3 startPos = (departureOriginPos != Vector3.zero) ? departureOriginPos : earthBody.transform.position;
                Vector3 endPos = targetBody.transform.position;
                Vector3 basePos;
                Vector3 tangentDir;
                float t = flightProgress;

                if (selectedPropulsion == PropulsionMode.WarpDrive || shipConfig.routeProfile == RouteProfile.DirectMaximumBurn)
                {
                    basePos = Vector3.Lerp(startPos, endPos, t);
                    tangentDir = endPos - startPos;
                }
                else
                {
                    Vector3 midArc;
                    switch (shipConfig.routeProfile)
                    {
                        case RouteProfile.HohmannElliptic:
                            midArc = Vector3.Lerp(startPos, endPos, 0.5f) + Vector3.up * 4.2f;
                            break;
                        case RouteProfile.GravityAssistSlingshot:
                            midArc = Vector3.Lerp(startPos, endPos, 0.35f) - Vector3.up * 3.8f;
                            break;
                        case RouteProfile.CustomManualWaypoint:
                            float infl = Mathf.Clamp(shipConfig.manualInflectionT, 0.05f, 0.95f);
                            midArc = Vector3.Lerp(startPos, endPos, infl) + Vector3.up * shipConfig.manualArcHeight;
                            break;
                        case RouteProfile.SafeShieldedCorridor:
                        default:
                            midArc = Vector3.Lerp(startPos, endPos, 0.5f) + Vector3.up * 2.5f;
                            break;
                    }

                    basePos = (1f - t) * (1f - t) * startPos + 2f * (1f - t) * t * midArc + t * t * endPos;
                    tangentDir = 2f * (1f - t) * (midArc - startPos) + 2f * t * (endPos - midArc);
                }

                // Aproximación gravitacional real en modo Manual hacia cuerpos masivos cercanos (Júpiter, Sol, etc.)
                if (!isAutopilotEnabled && selectedPropulsion != PropulsionMode.WarpDrive && currentVelocityKms > 0.01)
                {
                    Vector3 shipProbe = basePos + manualOrbitalOffset2D;
                    for (int b = 0; b < celestialBodies.Count; b++)
                    {
                        var cb = celestialBodies[b];
                        if (cb == null || cb == targetBody || cb.massKg < 1e26) continue;
                        Vector3 toBody = cb.transform.position - shipProbe;
                        float dist2D = toBody.magnitude;
                        if (dist2D > 0.8f && dist2D < 6.5f)
                        {
                            float massWeight = Mathf.Clamp((float)Math.Log10(cb.massKg / 1e25), 0.2f, 2.5f);
                            manualOrbitalOffset2D += toBody.normalized * (massWeight / (dist2D * dist2D) * Time.deltaTime * 0.45f);
                        }
                    }
                }

                // La desviación orbital se desvanece suavemente al acercarse al 100% si el piloto automático cierra la inserción
                float offsetFade = isAutopilotEnabled ? (1f - Mathf.SmoothStep(0.88f, 1.0f, t)) : 1f;
                Vector3 currentPos = basePos + manualOrbitalOffset2D * offsetFade;
                spaceshipObj.transform.position = currentPos;

                if (tangentDir != Vector3.zero)
                {
                    float angle = Mathf.Atan2(tangentDir.y, tangentDir.x) * Mathf.Rad2Deg - courseDeviationDeg * 0.5f;
                    spaceshipObj.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
                }
            }

            // Evaluación de Entorno Astrofísico y Supervivencia (Radiación, Asteroides, Púlsar, Agujero Negro)
            Vector2 ship2D = (spaceshipObj != null) ? new Vector2(spaceshipObj.transform.position.x, spaceshipObj.transform.position.y) : Vector2.zero;
            Vector2 sunPos = (sunBody != null) ? new Vector2(sunBody.transform.position.x, sunBody.transform.position.y) : new Vector2(-14f, 0f);
            Vector2 earthPos = (earthBody != null) ? new Vector2(earthBody.transform.position.x, earthBody.transform.position.y) : Vector2.zero;

            float distToEarth = Vector2.Distance(ship2D, earthPos);
            bool insideVanAllen = (distToEarth < 2.5f && flightProgress > 0.005f && selectedPropulsion != PropulsionMode.WarpDrive);

            float distToSun = Vector2.Distance(ship2D, sunPos);
            bool insideSolarCorona = (distToSun < 9.5f);
            bool insideAsteroidBelt = (distToSun >= 26f && distToSun <= 36f);

            bool insideJupiterMag = false;
            for (int i = 0; i < celestialBodies.Count; i++)
            {
                if (celestialBodies[i].bodyName.Contains("Júpiter"))
                {
                    if (Vector2.Distance(ship2D, new Vector2(celestialBodies[i].transform.position.x, celestialBodies[i].transform.position.y)) < 4.8f)
                    {
                        insideJupiterMag = true;
                    }
                    break;
                }
            }

            Vector2 pulsarPos = new Vector2(105f, -10f);
            bool insidePulsarBeam = (Vector2.Distance(ship2D, pulsarPos) < 7.5f);

            Vector2 blackHolePos = new Vector2(140f, 16f);
            bool insideBlackHoleAccretion = (Vector2.Distance(ship2D, blackHolePos) < 9.0f);

            bool insideSaturnRings = (targetBody != null && targetBody.bodyName.Contains("Saturno") && flightProgress >= 0.86f);
            bool insideDebrisZone = insideAsteroidBelt || insideSaturnRings;

            string currentHazardName = "";
            if (insidePulsarBeam) currentHazardName = "⚡ Haz Gamma de Púlsar PSR B1257+12";
            else if (insideBlackHoleAccretion) currentHazardName = "🕳️ Disco de Acreción de Cygnus X-1";
            else if (insideSolarCorona) currentHazardName = "☀️ Corona Solar Térmica (T > 2.500 K)";
            else if (insideJupiterMag) currentHazardName = "☣️ Magnetosfera Joviana Sincrotrón";
            else if (insideSaturnRings) currentHazardName = "🪐 Anillos de Saturno (Rocas y Hielo Orbital)";
            else if (insideAsteroidBelt) currentHazardName = "☄️ Cinturón Principal de Asteroides (Polvo ISM)";
            else if (insideVanAllen) currentHazardName = "⚠️ Cinturón de Van Allen Terrestre";

            double distSunKm = SpaceConstants.KmPerAU * Math.Max(0.1, (distToSun / 14.0));

            survivalSystem.UpdateSurvivalTick(
                Time.deltaTime,
                dtEarth,
                flightProgress,
                currentVelocityKms,
                calc.velocityFractionC,
                currentGForce,
                selectedPropulsion,
                shipConfig,
                distSunKm,
                insideVanAllen,
                insideJupiterMag,
                insideSolarCorona,
                insideDebrisZone,
                insidePulsarBeam,
                insideBlackHoleAccretion,
                currentHazardName,
                cabinPressureKpa,
                oxygenPercent,
                coolingPowerPct,
                shieldPowerPct,
                reactorMixturePct
            );

            if (!isAutopilotEnabled)
            {
                survivalSystem.ApplyManualFlightRisks(
                    Time.deltaTime,
                    selectedPropulsion,
                    manualThrottlePct,
                    courseDeviationDeg,
                    pitchDeviationDeg,
                    lateralDriftKm,
                    totalDistance,
                    fuelExhausted,
                    coolingPowerPct
                );
            }

            // Transmitir sacudida catastrófica a la cabina si está en secuencia de explosión
            if (cockpitManager != null)
            {
                cockpitManager.TriggerCatastropheShake(survivalSystem.isCatastropheActive, survivalSystem.catastropheTimer);
            }

            if (survivalSystem.isMissionFailed)
            {
                isFlying = false;
                flightStatus = "MISIÓN ABORTADA: " + survivalSystem.failureReason;
            }
        }

        /// <summary>
        /// Representa visualmente el estado del vuelo, la trayectoria con marcas y la estela.
        /// </summary>
        public void DrawView()
        {
            if (trajectoryLine != null && earthBody != null && targetBody != null)
            {
                Vector3 start = (departureOriginPos != Vector3.zero) ? departureOriginPos : earthBody.transform.position;
                Vector3 end = targetBody.transform.position;

                bool hasOrbitalReformation = isFlying && spaceshipObj != null && manualOrbitalOffset2D.sqrMagnitude > 0.015f;

                if (hasOrbitalReformation)
                {
                    // Reformación dinámica de órbita: traza nueva curva gravitacional desde la posición real desviada hacia el destino
                    int segments = 28;
                    trajectoryLine.positionCount = segments;
                    Vector3 shipNow = spaceshipObj.transform.position;
                    Vector3 tangentBias = (end - shipNow).normalized * 2.5f + manualOrbitalOffset2D * 0.65f;
                    Vector3 reformedMid = Vector3.Lerp(shipNow, end, 0.45f) + tangentBias * 0.5f;
                    for (int i = 0; i < segments; i++)
                    {
                        float t = (float)i / (segments - 1);
                        Vector3 p = (1f - t) * (1f - t) * shipNow + 2f * (1f - t) * t * reformedMid + t * t * end;
                        trajectoryLine.SetPosition(i, p);
                    }
                }
                else if (selectedPropulsion == PropulsionMode.WarpDrive || shipConfig.routeProfile == RouteProfile.DirectMaximumBurn)
                {
                    trajectoryLine.positionCount = 2;
                    trajectoryLine.SetPosition(0, start);
                    trajectoryLine.SetPosition(1, end);
                }
                else
                {
                    int segments = 28;
                    trajectoryLine.positionCount = segments;
                    Vector3 midArc;
                    switch (shipConfig.routeProfile)
                    {
                        case RouteProfile.HohmannElliptic:
                            midArc = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 4.2f;
                            break;
                        case RouteProfile.GravityAssistSlingshot:
                            midArc = Vector3.Lerp(start, end, 0.35f) - Vector3.up * 3.8f;
                            break;
                        case RouteProfile.CustomManualWaypoint:
                            float infl = Mathf.Clamp(shipConfig.manualInflectionT, 0.05f, 0.95f);
                            midArc = Vector3.Lerp(start, end, infl) + Vector3.up * shipConfig.manualArcHeight;
                            break;
                        case RouteProfile.SafeShieldedCorridor:
                        default:
                            midArc = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 2.5f;
                            break;
                    }

                    for (int i = 0; i < segments; i++)
                    {
                        float t = (float)i / (segments - 1);
                        Vector3 p = (1f - t) * (1f - t) * start + 2f * (1f - t) * t * midArc + t * t * end;
                        trajectoryLine.SetPosition(i, p);
                    }
                }

                Color trajColor = selectedPropulsion switch
                {
                    PropulsionMode.WarpDrive => new Color(0f, 1f, 1f, 0.85f),
                    PropulsionMode.Antimatter => new Color(0.85f, 0.3f, 1f, 0.85f),
                    _ => new Color(1f, 0.6f, 0.15f, 0.85f)
                };
                trajectoryLine.startColor = trajColor;
                trajectoryLine.endColor = trajColor;

                // Actualizar marcas de porcentaje a lo largo de la trayectoria (25%, 50%, 75%)
                if (tickMarkers != null && tickMarkers.Length == 3)
                {
                    Vector3 perp = Vector3.Cross(end - start, Vector3.forward).normalized * 0.5f;
                    float[] fractions = new float[] { 0.25f, 0.50f, 0.75f };
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 mid;
                        if (shipConfig.routeProfile == RouteProfile.SafeShieldedCorridor && selectedPropulsion != PropulsionMode.WarpDrive)
                        {
                            Vector3 midArc = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 1.5f;
                            float t = fractions[i];
                            mid = (1f - t) * (1f - t) * start + 2f * (1f - t) * t * midArc + t * t * end;
                        }
                        else
                        {
                            mid = Vector3.Lerp(start, end, fractions[i]);
                        }
                        tickMarkers[i].SetPosition(0, mid - perp);
                        tickMarkers[i].SetPosition(1, mid + perp);
                        tickMarkers[i].startColor = trajColor;
                        tickMarkers[i].endColor = trajColor;
                    }
                }
            }

            // Anillo toroidal de curvatura de Alcubierre
            if (warpBubbleVisual != null)
            {
                bool showWarp = isFlying && selectedPropulsion == PropulsionMode.WarpDrive;
                warpBubbleVisual.SetActive(showWarp);
                if (showWarp)
                {
                    float pulse = 1.0f + 0.15f * Mathf.Sin(Time.time * 8f);
                    warpBubbleVisual.transform.localScale = Vector3.one * (1.6f * pulse);
                }
            }
        }

        public void StartFlight()
        {
            if (targetBody == null) return;
            survivalSystem.Reset();
            survivalSystem.isPresetSafeShielding = isPresetMissionActive;
            survivalSystem.isISMDeflectorActive = defaultISMDeflectorForPreset || isPresetMissionActive || (selectedPropulsion != PropulsionMode.Chemical && shipConfig.shieldThickness >= ShieldThickness.Reinforced_5cm);
            isMissionSuccessModalOpen = false;
            isFlying = true;
            isRewinding = false;
            flightProgress = 0f;
            flightElapsedTimeEarth = 0.0;
            flightElapsedTimeShip = 0.0;
            currentDistanceCoveredKm = 0.0;
            // Química despega desde reposo (0 km/s); Antimateria y Alcubierre parten en órbita LEO (~7.8 km/s)
            currentVelocityKms = (selectedPropulsion == PropulsionMode.Chemical) ? 0.0 : 7.8;
            currentVelocityFractionC = currentVelocityKms / SpaceConstants.SpeedOfLight_kms;
            currentLorentzGamma = 1.0;
            isInertialCoast = false;
            manualOrbitalOffset2D = Vector3.zero;
            courseDeviationDeg = 0f;
            pitchDeviationDeg = 0f;
            lateralDriftKm = 0.0;
            extraManualFuelBurnKg = 0.0;
            manualThrottlePct = 100f;
            landingAltitudeKm = 0.0;
            descentVelocityMs = 0.0;
            flightStatus = $"Iniciando trayectoria hacia {targetBody.bodyName} vía {selectedPropulsion}...";

            if (shipTrail != null) shipTrail.Clear();

            if (currentPerspective == ViewPerspective.TacticalMap2D)
            {
                if (spaceCamera != null && spaceshipObj != null)
                {
                    spaceCamera.SetMode(CameraFollowMode.FollowShip, spaceshipObj.transform, 6.0f);
                }
            }
            else
            {
                if (spaceCamera != null) spaceCamera.enabled = false;
                if (cockpitManager != null)
                {
                    cockpitManager.gameObject.SetActive(true);
                    cockpitManager.EnableCockpitPOV();
                    cockpitManager.SetCockpitMode(selectedPropulsion);
                }
            }

            Debug.Log($"[DESPEGUE] Vuelo iniciado hacia {targetBody.bodyName}");
        }

        public void ResetToEarth()
        {
            isFlying = false;
            isRewinding = false;
            isMissionSuccessModalOpen = false;
            launchCountdownTimer = -1f;
            launchBannerFadeTimer = 0f;
            isInspectingDashboard = false;
            survivalSystem.Reset();
            flightProgress = 0f;
            currentDistanceCoveredKm = 0.0;
            currentVelocityKms = 0.0;
            currentVelocityFractionC = 0.0;
            currentLorentzGamma = 1.0;
            currentKineticEnergyJ = 0.0;
            currentPotentialEnergyJ = 0.0;
            currentMomentumKgMs = 0.0;
            currentAtmosphericDragMs2 = 0.0;
            isInertialCoast = false;
            manualOrbitalOffset2D = Vector3.zero;
            if (cockpitManager != null)
            {
                cockpitManager.TriggerCatastropheShake(false, 0f);
                cockpitManager.LookForward();
            }
            if (targetBody != null) currentRemainingDistanceKm = targetBody.distanceFromEarthKm;
            flightElapsedTimeEarth = 0.0;
            flightElapsedTimeShip = 0.0;
            courseDeviationDeg = 0f;
            pitchDeviationDeg = 0f;
            lateralDriftKm = 0.0;
            extraManualFuelBurnKg = 0.0;
            manualThrottlePct = 100f;
            cabinPressureKpa = 101.3f;
            oxygenPercent = 21.0f;
            coolingPowerPct = 100f;
            shieldPowerPct = 100f;
            reactorMixturePct = 100f;
            landingAltitudeKm = 0.0;
            descentVelocityMs = 0.0;
            flightStatus = "En órbita terrestre, trayectoria en reposo.";

            if (targetBody != null && (selectedPropulsion == PropulsionMode.Chemical || selectedPropulsion == PropulsionMode.Antimatter))
            {
                FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage);
                currentRemainingFuelKg = calc.fuelMassKg * (shipConfig.fuelLoadingPercentage / 100.0);
            }

            if (spaceshipObj != null && earthBody != null)
            {
                spaceshipObj.transform.position = earthBody.transform.position + new Vector3(0.9f, 0.3f, 0f);
                spaceshipObj.transform.rotation = Quaternion.identity;
            }

            if (shipTrail != null) shipTrail.Clear();

            if (currentPerspective == ViewPerspective.TacticalMap2D)
            {
                if (spaceCamera != null && earthBody != null)
                {
                    spaceCamera.SetMode(CameraFollowMode.FocusEarth, earthBody.transform, 6.0f);
                }
            }
            else
            {
                if (spaceCamera != null) spaceCamera.enabled = false;
                if (cockpitManager != null)
                {
                    cockpitManager.gameObject.SetActive(true);
                    cockpitManager.EnableCockpitPOV();
                    cockpitManager.SetCockpitMode(selectedPropulsion);
                }
            }
        }

        public void SetDestination(int index)
        {
            if (index < 0 || index >= celestialBodies.Count) return;

            selectedDestinationIndex = index;
            targetBody = celestialBodies[index];
            currentRemainingDistanceKm = targetBody.distanceFromEarthKm;

            if (cockpitManager != null && targetBody != null)
            {
                Color targetColor = (fullCosmosData != null && index >= 0 && index < fullCosmosData.Length)
                    ? fullCosmosData[index].color
                    : targetBody.orbitColor;
                cockpitManager.SetTargetDestination(targetBody.bodyName, targetColor, targetBody.canLandOnSurface);
            }

            if (!isFlying)
            {
                ResetToEarth();
            }

            Debug.Log($"Destino seleccionado: {targetBody.bodyName} ({SpaceConstants.FormatDistance(targetBody.distanceFromEarthKm)})");
        }

        // --- DEFINICIÓN PRECISA DEL ESCENARIO CÓSMICO (POSICIONES Y TAMAÑOS NORMALIZADOS) ---
        private void InitializeCosmosData()
        {
            // El Sol está situado en (-14, 0). La Tierra (1 UA) está en (0, 0). Distancia Sol-Tierra = 14 unidades Unity.
            // Todos los planetas se ubican en radios orbitales precisos con ángulos estéticos no superpuestos.
            fullCosmosData = new CelestialData[]
            {
                // 1. Sol
                new CelestialData {
                    name = "Sol (Centro del Sistema)",
                    distanceKm = 149597870.7,
                    distanceAU = 1.0,
                    visualPos = new Vector2(-14.0f, 0.0f),
                    visualDiameter = 3.6f,
                    color = Color.yellow,
                    category = BodyCategory.Star,
                    description = "Estrella central. Masa: 1.989 × 10³⁰ kg. Fuente gravitacional primaria del sistema solar."
                },
                // 2. Mercurio (~0.39 UA -> radio 5.4 desde el Sol)
                new CelestialData {
                    name = "Mercurio",
                    distanceKm = 91691000.0,
                    distanceAU = 0.387,
                    visualPos = new Vector2(-10.2f, 3.8f),
                    visualDiameter = 0.55f,
                    color = new Color(0.75f, 0.75f, 0.75f),
                    category = BodyCategory.Planet,
                    description = "Planeta rocoso más interior. Sin atmósfera y con gran oscilación térmica (-180 °C a 430 °C)."
                },
                // 3. Venus (~0.72 UA -> radio 9.8 desde el Sol)
                new CelestialData {
                    name = "Venus",
                    distanceKm = 41400000.0,
                    distanceAU = 0.723,
                    visualPos = new Vector2(-8.4f, -8.0f),
                    visualDiameter = 0.95f,
                    color = new Color(0.95f, 0.85f, 0.55f),
                    category = BodyCategory.Planet,
                    description = "Efecto invernadero desbocado con densa atmósfera de CO2. Presión 92 atm y 465 °C."
                },
                // 4. Luna (Satélite natural de la Tierra en el origen)
                new CelestialData {
                    name = "Luna",
                    distanceKm = 384400.0,
                    distanceAU = 0.00257,
                    visualPos = new Vector2(1.8f, 1.2f),
                    visualDiameter = 0.40f,
                    color = new Color(0.85f, 0.85f, 0.85f),
                    category = BodyCategory.Moon,
                    description = "Satélite natural terrestre a 384.400 km. Banco de pruebas para propulsión lunar."
                },
                // 5. Marte (~1.52 UA -> radio 21.0 desde el Sol)
                new CelestialData {
                    name = "Marte",
                    distanceKm = 225000000.0,
                    distanceAU = 1.524,
                    visualPos = new Vector2(5.7f, 7.2f),
                    visualDiameter = 0.75f,
                    color = new Color(1f, 0.4f, 0.2f),
                    category = BodyCategory.Planet,
                    description = "Planeta rojo con cañones colosales (Valles Marineris) y monte Olimpo."
                },
                // 6. Cinturón Principal de Asteroides (Ceres) (~2.8 UA -> radio 32.0 desde el Sol)
                new CelestialData {
                    name = "Cinturón de Asteroides (Ceres)",
                    distanceKm = 414000000.0,
                    distanceAU = 2.77,
                    visualPos = new Vector2(16.5f, -11.0f),
                    visualDiameter = 0.65f,
                    color = new Color(0.7f, 0.65f, 0.6f),
                    category = BodyCategory.DeepSpaceRegion,
                    description = "Región toroidal con millones de asteroides y el planeta enano Ceres."
                },
                // 7. Júpiter (~5.2 UA -> radio 46.0 desde el Sol)
                new CelestialData {
                    name = "Júpiter",
                    distanceKm = 778500000.0,
                    distanceAU = 5.204,
                    visualPos = new Vector2(30.4f, 11.9f),
                    visualDiameter = 2.20f,
                    color = new Color(0.9f, 0.7f, 0.5f),
                    category = BodyCategory.Planet,
                    description = "Gigante gaseoso colosal con 95 lunas y la emblemática Gran Mancha Roja."
                },
                // 8. Saturno (~9.58 UA -> radio 62.0 desde el Sol)
                new CelestialData {
                    name = "Saturno",
                    distanceKm = 1433000000.0,
                    distanceAU = 9.582,
                    visualPos = new Vector2(45.0f, -19.2f),
                    visualDiameter = 2.00f,
                    color = new Color(0.95f, 0.88f, 0.65f),
                    category = BodyCategory.Planet,
                    description = "Magnífica joya del sistema solar con su vasto sistema de anillos de hielo y polvo."
                },
                // 9. Urano (~19.2 UA -> radio 80.0 desde el Sol)
                new CelestialData {
                    name = "Urano",
                    distanceKm = 2871000000.0,
                    distanceAU = 19.22,
                    visualPos = new Vector2(60.2f, 26.0f),
                    visualDiameter = 1.40f,
                    color = new Color(0.55f, 0.85f, 0.95f),
                    category = BodyCategory.Planet,
                    description = "Gigante de hielo con eje de rotación tumbado 98° y atmósfera helada de metano."
                },
                // 10. Neptuno (~30.0 UA -> radio 98.0 desde el Sol)
                new CelestialData {
                    name = "Neptuno",
                    distanceKm = 4495000000.0,
                    distanceAU = 30.05,
                    visualPos = new Vector2(81.8f, -20.4f),
                    visualDiameter = 1.40f,
                    color = new Color(0.25f, 0.45f, 0.95f),
                    category = BodyCategory.Planet,
                    description = "El planeta más lejano del Sistema Solar. Vientos supersónicos de más de 2.100 km/h."
                },
                // 11. Plutón (~40 UA -> radio 116.0 desde el Sol)
                new CelestialData {
                    name = "Plutón (Cinturón de Kuiper)",
                    distanceKm = 5906000000.0,
                    distanceAU = 39.48,
                    visualPos = new Vector2(100.8f, 16.2f),
                    visualDiameter = 0.50f,
                    color = new Color(0.75f, 0.65f, 0.55f),
                    category = BodyCategory.Planet,
                    description = "Planeta enano con glaciares de nitrógeno sólido (Tombaugh Regio)."
                },
                // 12. Cinturón de Kuiper Exterior (50 UA)
                new CelestialData {
                    name = "Cinturón de Kuiper Exterior",
                    distanceKm = 50.0 * SpaceConstants.KmPerAU,
                    distanceAU = 50.0,
                    visualPos = new Vector2(122.0f, -14.0f),
                    visualDiameter = 1.0f,
                    color = new Color(0.5f, 0.7f, 0.9f),
                    category = BodyCategory.DeepSpaceRegion,
                    description = "Enjambre de cometas y cuerpos transneptunianos congelados."
                },
                // 13. Heliopausa (120 UA)
                new CelestialData {
                    name = "Heliopausa (Frontera Solar)",
                    distanceKm = 120.0 * SpaceConstants.KmPerAU,
                    distanceAU = 120.0,
                    visualPos = new Vector2(142.0f, 18.0f),
                    visualDiameter = 1.2f,
                    color = new Color(0.4f, 0.8f, 1f),
                    category = BodyCategory.DeepSpaceRegion,
                    description = "Límite donde la presión del viento solar se equilibra con el medio interestelar."
                },
                // 14. Nube de Oort (10.000 UA)
                new CelestialData {
                    name = "Nube de Oort (Límite Gravitacional)",
                    distanceKm = 10000.0 * SpaceConstants.KmPerAU,
                    distanceAU = 10000.0,
                    visualPos = new Vector2(168.0f, -22.0f),
                    visualDiameter = 1.5f,
                    color = new Color(0.6f, 0.9f, 1f),
                    category = BodyCategory.DeepSpaceRegion,
                    description = "Nube esférica primordial de cometas que rodea todo el Sistema Solar."
                },
                // 15. Próxima Centauri (4.246 años luz)
                new CelestialData {
                    name = "Próxima Centauri",
                    distanceKm = 4.246 * SpaceConstants.KmPerLightYear,
                    distanceAU = 4.246 * SpaceConstants.AUPerLightYear,
                    visualPos = new Vector2(200.0f, 22.0f),
                    visualDiameter = 1.6f,
                    color = new Color(1f, 0.35f, 0.3f),
                    category = BodyCategory.InterstellarStar,
                    description = "Enana roja más cercana a nuestro Sol a 4.24 años luz. Alberga el exoplaneta Próxima b."
                },
                // 16. Alfa Centauri A/B (4.37 años luz)
                new CelestialData {
                    name = "Alfa Centauri A/B",
                    distanceKm = 4.37 * SpaceConstants.KmPerLightYear,
                    distanceAU = 4.37 * SpaceConstants.AUPerLightYear,
                    visualPos = new Vector2(214.0f, 28.0f),
                    visualDiameter = 1.8f,
                    color = new Color(1f, 0.9f, 0.4f),
                    category = BodyCategory.InterstellarStar,
                    description = "Sistema estelar binario de estrellas de tipo solar a 4.37 años luz."
                },
                // 17. Sirio (8.6 años luz)
                new CelestialData {
                    name = "Sirio (Estrella más brillante)",
                    distanceKm = 8.6 * SpaceConstants.KmPerLightYear,
                    distanceAU = 8.6 * SpaceConstants.AUPerLightYear,
                    visualPos = new Vector2(242.0f, -30.0f),
                    visualDiameter = 2.0f,
                    color = new Color(0.8f, 0.95f, 1f),
                    category = BodyCategory.InterstellarStar,
                    description = "Estrella blanca tipo A1V en Can Mayor, dos veces más masiva que el Sol."
                },
                // 18. Centro Galáctico (26.670 años luz)
                new CelestialData {
                    name = "Centro Galáctico (Sagitario A*)",
                    distanceKm = 26670.0 * SpaceConstants.KmPerLightYear,
                    distanceAU = 26670.0 * SpaceConstants.AUPerLightYear,
                    visualPos = new Vector2(285.0f, 35.0f),
                    visualDiameter = 2.8f,
                    color = new Color(0.9f, 0.3f, 1f),
                    category = BodyCategory.InterstellarStar,
                    description = "Agujero negro supermasivo de 4 millones de masas solares en el núcleo de la Vía Láctea."
                },
                // 19. Galaxia de Andrómeda (2.537.000 años luz)
                new CelestialData {
                    name = "Galaxia de Andrómeda (M31)",
                    distanceKm = 2537000.0 * SpaceConstants.KmPerLightYear,
                    distanceAU = 2537000.0 * SpaceConstants.AUPerLightYear,
                    visualPos = new Vector2(340.0f, -40.0f),
                    visualDiameter = 3.8f,
                    color = new Color(0.7f, 0.9f, 1f),
                    category = BodyCategory.Galaxy,
                    description = "Galaxia espiral gigante vecina con más de 1 billón de estrellas en el Grupo Local."
                }
            };
        }

        private void BuildCosmosEnvironment()
        {
            cosmos2DRoot = new GameObject("Cosmos2D_Root");

            // 1. Fondo negro espacial profundo con campo procedural nítido de puntitos estelares (sin PNG borroso)
            if (Camera.main != null)
            {
                Camera.main.backgroundColor = new Color(0.008f, 0.010f, 0.018f);
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
            }
            BuildProcedural2DStarfield(cosmos2DRoot.transform);

            // 2. Tierra como origen de referencia en el centro (0, 0, 0)
            GameObject earthObj = new GameObject("Tierra (Origen)");
            earthObj.transform.SetParent(cosmos2DRoot.transform);
            earthObj.transform.position = Vector3.zero;
            earthBody = earthObj.AddComponent<CelestialBody>();
            earthBody.bodyName = "Tierra";
            earthBody.isReferenceOrigin = true;
            earthBody.realRadiusKm = 6371.0;
            earthBody.realDistanceAU = 1.0;
            earthBody.distanceFromEarthKm = 0.0;
            earthBody.visualRadius = 1.20f;
            earthBody.bodySprite = earthSprite;

            var earthRenderer = earthObj.GetComponent<SpriteRenderer>();
            earthRenderer.sprite = earthSprite;
            earthRenderer.sortingOrder = 3;

            Vector3 sunCenter = new Vector3(-14.0f, 0.0f, 0.0f);
            earthBody.ConfigurePhysicalProperties();
            earthBody.InitializeOrbit(sunCenter);

            // 3. Crear todos los cuerpos celestes con posiciones y escalas calibradas
            celestialBodies.Clear();

            foreach (var data in fullCosmosData)
            {
                GameObject obj = new GameObject(data.name);
                obj.transform.SetParent(cosmos2DRoot.transform);
                obj.transform.position = new Vector3(data.visualPos.x, data.visualPos.y, 0f);

                CelestialBody body = obj.AddComponent<CelestialBody>();
                body.bodyName = data.name;
                body.realDistanceAU = data.distanceAU;
                body.distanceFromEarthKm = data.distanceKm;
                body.visualRadius = data.visualDiameter;
                body.category = data.category;
                body.orbitColor = new Color(data.color.r, data.color.g, data.color.b, 0.35f);

                // Centro orbital: El Sol para planetas, o la Tierra para la Luna
                bool isMoon = data.name.Contains("Luna");
                body.orbitCenter = isMoon ? Vector3.zero : sunCenter;
                body.parentBody = isMoon ? earthBody : null;
                body.ConfigurePhysicalProperties();
                body.InitializeOrbit(sunCenter, isMoon ? earthBody : null);

                var ren = obj.GetComponent<SpriteRenderer>();
                ren.sortingOrder = 3;

                // Asignación de sprites normalizados
                if (data.name.Contains("Sol")) { ren.sprite = sunSprite; sunBody = body; }
                else if (data.name.Contains("Mercurio")) ren.sprite = mercurySprite;
                else if (data.name.Contains("Venus")) ren.sprite = venusSprite;
                else if (data.name.Contains("Luna")) ren.sprite = moonSprite;
                else if (data.name.Contains("Marte")) ren.sprite = marsSprite;
                else if (data.name.Contains("Ceres") || data.name.Contains("Asteroide")) ren.sprite = asteroidSprite;
                else if (data.name.Contains("Júpiter")) ren.sprite = jupiterSprite;
                else if (data.name.Contains("Saturno")) ren.sprite = saturnSprite;
                else if (data.name.Contains("Urano")) ren.sprite = uranusSprite;
                else if (data.name.Contains("Neptuno")) ren.sprite = neptuneSprite;
                else if (data.name.Contains("Plutón")) ren.sprite = plutoSprite;
                else
                {
                    ren.sprite = CreateCircularSprite(data.color);
                }

                celestialBodies.Add(body);
            }

            // 4. Generar Enjambre realista del Cinturón de Asteroides (entre Marte y Júpiter)
            SpawnAsteroidBeltSwarm(sunCenter, 28f, 35f, 40);
        }

        private void BuildProcedural2DStarfield(Transform parent)
        {
            GameObject starObj = new GameObject("Procedural2D_Starfield");
            starObj.transform.SetParent(parent, false);
            starObj.transform.position = new Vector3(85f, 0f, 18f);

            ParticleSystem ps = starObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 1100;
            main.startLifetime = Mathf.Infinity;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.enabled = false;

            var psRend = starObj.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(sh);
            Texture2D dotTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float dx = (x - 7.5f) / 7.5f;
                    float dy = (y - 7.5f) / 7.5f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            dotTex.Apply();
            mat.mainTexture = dotTex;
            psRend.material = mat;
            psRend.sortingOrder = -15;

            var particles = new ParticleSystem.Particle[1100];
            System.Random rng = new System.Random(42);
            for (int i = 0; i < particles.Length; i++)
            {
                float px = (float)(rng.NextDouble() * 760.0 - 260.0);
                float py = (float)(rng.NextDouble() * 440.0 - 220.0);
                particles[i].position = new Vector3(px, py, 0f);
                particles[i].startSize = 0.25f + (float)rng.NextDouble() * 0.85f;
                particles[i].remainingLifetime = 1e6f;
                particles[i].startLifetime = 1e6f;
                double tint = rng.NextDouble();
                Color c = tint < 0.72 ? new Color(0.95f, 0.97f, 1f, 0.88f)
                        : (tint < 0.88 ? new Color(0.75f, 0.88f, 1f, 0.82f)
                        : new Color(1f, 0.90f, 0.72f, 0.80f));
                particles[i].startColor = c;
            }
            ps.SetParticles(particles, particles.Length);
        }

        private void SpawnAsteroidBeltSwarm(Vector3 center, float rMin, float rMax, int count)
        {
            GameObject beltParent = new GameObject("Cinturón_Asteroides_Swarm");
            if (cosmos2DRoot != null) beltParent.transform.SetParent(cosmos2DRoot.transform);

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.06f, 0.06f);
                float radius = UnityEngine.Random.Range(rMin, rMax);
                Vector3 pos = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0.1f);

                GameObject ast = new GameObject($"Asteroide_{i}");
                ast.transform.SetParent(beltParent.transform);
                ast.transform.position = pos;
                float s = UnityEngine.Random.Range(0.20f, 0.40f);
                ast.transform.localScale = new Vector3(s, s, s);

                var sr = ast.AddComponent<SpriteRenderer>();
                sr.sprite = asteroidSprite;
                sr.sortingOrder = 2;
                sr.color = new Color(0.85f, 0.8f, 0.75f, 0.85f);

                asteroidBeltObjects.Add(ast);
            }
        }

        private void SetupSpaceship()
        {
            spaceshipObj = new GameObject("Nave Científica (Alcubierre)");
            if (cosmos2DRoot != null) spaceshipObj.transform.SetParent(cosmos2DRoot.transform);
            spaceshipObj.transform.position = new Vector3(0.9f, 0.3f, 0f);
            spaceshipObj.transform.localScale = Vector3.one * 0.55f;

            var sr = spaceshipObj.AddComponent<SpriteRenderer>();
            sr.sprite = shipSprite;
            sr.sortingOrder = 6;

            // Anillo toroidal de curvatura de Alcubierre
            warpBubbleVisual = new GameObject("WarpBubbleEffect");
            warpBubbleVisual.transform.SetParent(spaceshipObj.transform);
            warpBubbleVisual.transform.localPosition = Vector3.zero;

            var bubbleRenderer = warpBubbleVisual.AddComponent<SpriteRenderer>();
            bubbleRenderer.sprite = CreateGlowRingSprite(new Color(0f, 0.85f, 1f, 0.65f));
            bubbleRenderer.sortingOrder = 5;
            warpBubbleVisual.SetActive(false);

            // Estela de trayectoria detrás de la nave
            shipTrail = spaceshipObj.AddComponent<TrailRenderer>();
            shipTrail.time = 6.0f;
            shipTrail.startWidth = 0.15f;
            shipTrail.endWidth = 0.02f;
            shipTrail.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            shipTrail.startColor = new Color(0f, 1f, 1f, 0.85f);
            shipTrail.endColor = new Color(0.5f, 0f, 1f, 0f);
        }

        private void SetupTrajectoryAndTrail()
        {
            GameObject lineObj = new GameObject("TrajectoryLine");
            if (cosmos2DRoot != null) lineObj.transform.SetParent(cosmos2DRoot.transform);
            trajectoryLine = lineObj.AddComponent<LineRenderer>();
            trajectoryLine.useWorldSpace = true;
            trajectoryLine.startWidth = 0.06f;
            trajectoryLine.endWidth = 0.06f;
            trajectoryLine.sortingOrder = 2;

            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            trajectoryLine.material = mat;

            // Crear marcas de distancia a lo largo de la trayectoria (25%, 50%, 75%)
            tickMarkers = new LineRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject tickObj = new GameObject($"TrajectoryTick_{i}");
                tickObj.transform.SetParent(lineObj.transform);
                var lr = tickObj.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.positionCount = 2;
                lr.startWidth = 0.05f;
                lr.endWidth = 0.05f;
                lr.material = mat;
                lr.sortingOrder = 3;
                tickMarkers[i] = lr;
            }
        }

        private void SetupAstronomicalGrid()
        {
            GameObject gridObj = new GameObject("AstronomicalGrid");
            if (cosmos2DRoot != null) gridObj.transform.SetParent(cosmos2DRoot.transform);
            astroGrid = gridObj.AddComponent<AstronomicalGrid>();
            astroGrid.sunCenter = new Vector3(-14.0f, 0.0f, 0.0f);
            astroGrid.gridOpacity = 0.18f;
        }

        private void LoadAllSprites()
        {
            earthSprite = LoadTextureAsSprite("Assets/Textures/Earth.png");
            sunSprite = LoadTextureAsSprite("Assets/Textures/Sun.png");
            mercurySprite = LoadTextureAsSprite("Assets/Textures/Mercury.png");
            venusSprite = LoadTextureAsSprite("Assets/Textures/Venus.png");
            marsSprite = LoadTextureAsSprite("Assets/Textures/Mars.png");
            moonSprite = LoadTextureAsSprite("Assets/Textures/Moon.png");
            jupiterSprite = LoadTextureAsSprite("Assets/Textures/Jupiter.png");
            saturnSprite = LoadTextureAsSprite("Assets/Textures/Saturn.png");
            uranusSprite = LoadTextureAsSprite("Assets/Textures/Uranus.png");
            neptuneSprite = LoadTextureAsSprite("Assets/Textures/Neptune.png");
            plutoSprite = LoadTextureAsSprite("Assets/Textures/Pluto.png");
            asteroidSprite = LoadTextureAsSprite("Assets/Textures/Asteroid.png");
            shipSprite = LoadTextureAsSprite("Assets/Textures/Spaceship.png");
            spaceBgSprite = LoadTextureAsSprite("Assets/Textures/DeepSpaceBackground.jpg");
        }

        /// <summary>
        /// Carga cualquier textura y normaliza su escala con PixelsPerUnit = Max(ancho, alto),
        /// de modo que todas las texturas tengan exactamente 1.0 x 1.0 unidades de tamaño base nativo.
        /// Esto previene definitivamente que sprites de alta resolución (1024x1024) se vean colosales o superpuestos.
        /// </summary>
        private Sprite LoadTextureAsSprite(string path)
        {
            if (System.IO.File.Exists(path))
            {
                byte[] bytes = System.IO.File.ReadAllBytes(path);
                Texture2D tex = new Texture2D(2, 2);
                if (tex.LoadImage(bytes))
                {
                    float ppu = Mathf.Max(tex.width, tex.height);
                    return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
                }
            }
            return null;
        }

        private Sprite CreateCircularSprite(Color color)
        {
            int size = 64;
            Texture2D tex = new Texture2D(size, size);
            float radius = size * 0.46f;
            Vector2 center = new Vector2(size / 2f, size / 2f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d <= radius)
                    {
                        float edge = Mathf.Clamp01((radius - d) / 2f);
                        tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * edge));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private Sprite CreateGlowRingSprite(Color color)
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size);
            float rInner = size * 0.28f;
            float rOuter = size * 0.46f;
            Vector2 center = new Vector2(size / 2f, size / 2f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d >= rInner && d <= rOuter)
                    {
                        float mid = (rInner + rOuter) / 2f;
                        float intensity = 1f - (Mathf.Abs(d - mid) / (rOuter - mid));
                        tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * intensity));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        // --- SISTEMA DE ESCALADO Y RENDERIZADO DE INTERFAZ GRÁFICA FUTURISTA ---
        private Vector2 destScrollPos = Vector2.zero;

        private Texture2D MakeSolidTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            Texture2D tex = new Texture2D(width, height);
            tex.SetPixels(pix);
            tex.Apply();
            return tex;
        }

        private void InitializeGUIStyles()
        {
            if (stylesInitialized) return;

            texPanelDark = MakeSolidTex(2, 2, new Color(0.04f, 0.07f, 0.13f, 0.94f));
            texPanelAccent = MakeSolidTex(2, 2, new Color(0.06f, 0.12f, 0.22f, 0.95f));
            texButtonPrimary = MakeSolidTex(2, 2, new Color(0.02f, 0.52f, 0.42f, 0.95f));
            texButtonPrimaryHover = MakeSolidTex(2, 2, new Color(0.05f, 0.72f, 0.58f, 1.0f));
            texButtonSecondary = MakeSolidTex(2, 2, new Color(0.09f, 0.16f, 0.28f, 0.92f));
            texButtonSecondaryHover = MakeSolidTex(2, 2, new Color(0.14f, 0.25f, 0.42f, 0.98f));
            texBarGreen = MakeSolidTex(2, 2, new Color(0.0f, 0.92f, 0.45f, 1.0f));
            texBarCyan = MakeSolidTex(2, 2, new Color(0.0f, 0.88f, 1.0f, 1.0f));
            texBarRed = MakeSolidTex(2, 2, new Color(1.0f, 0.22f, 0.22f, 1.0f));
            texBarYellow = MakeSolidTex(2, 2, new Color(1.0f, 0.78f, 0.15f, 1.0f));
            texAlertGreen = MakeSolidTex(2, 2, new Color(0.06f, 0.42f, 0.22f, 0.95f));
            texAlertAmber = MakeSolidTex(2, 2, new Color(0.85f, 0.52f, 0.05f, 0.95f));
            texAlertRed = MakeSolidTex(2, 2, new Color(0.85f, 0.12f, 0.12f, 0.95f));
            texVignette = MakeSolidTex(2, 2, new Color(0.01f, 0.02f, 0.04f, 0.85f));

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = new Color(0.0f, 0.92f, 1.0f);

            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter
            };
            subtitleStyle.normal.textColor = new Color(0.70f, 0.84f, 0.96f);

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            headerStyle.normal.textColor = Color.white;

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
                richText = true
            };
            bodyStyle.normal.textColor = new Color(0.85f, 0.92f, 0.98f);

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                richText = true
            };
            smallStyle.normal.textColor = new Color(0.68f, 0.78f, 0.88f);

            panelBoxStyle = new GUIStyle(GUI.skin.box);
            panelBoxStyle.normal.background = texPanelDark;
            panelBoxStyle.border = new RectOffset(4, 4, 4, 4);

            presetCardStyle = new GUIStyle(GUI.skin.box);
            presetCardStyle.normal.background = texPanelAccent;
            presetCardStyle.border = new RectOffset(4, 4, 4, 4);
            presetCardStyle.padding = new RectOffset(14, 14, 8, 8);
            presetCardStyle.margin = new RectOffset(0, 0, 4, 6);

            presetTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                richText = true,
                wordWrap = false
            };
            presetTitleStyle.normal.textColor = Color.white;

            telemetryCardStyle = new GUIStyle(GUI.skin.box);
            telemetryCardStyle.normal.background = texPanelDark;
            telemetryCardStyle.border = new RectOffset(4, 4, 4, 4);

            buttonPrimaryStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            buttonPrimaryStyle.normal.background = texButtonPrimary;
            buttonPrimaryStyle.hover.background = texButtonPrimaryHover;
            buttonPrimaryStyle.normal.textColor = Color.white;
            buttonPrimaryStyle.hover.textColor = Color.white;

            buttonSecondaryStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };
            buttonSecondaryStyle.normal.background = texButtonSecondary;
            buttonSecondaryStyle.hover.background = texButtonSecondaryHover;
            buttonSecondaryStyle.normal.textColor = new Color(0.85f, 0.92f, 1.0f);
            buttonSecondaryStyle.hover.textColor = Color.white;

            stylesInitialized = true;
        }

        private void BeginGUIScaling()
        {
            float targetW = 1920f;
            float targetH = 1080f;
            float scaleX = (float)Screen.width / targetW;
            float scaleY = (float)Screen.height / targetH;
            float scale = Mathf.Min(scaleX, scaleY);
            if (scale < 0.15f) scale = 0.15f;

            float offsetX = (Screen.width - targetW * scale) * 0.5f;
            float offsetY = (Screen.height - targetH * scale) * 0.5f;

            GUI.matrix = Matrix4x4.TRS(new Vector3(offsetX, offsetY, 0), Quaternion.identity, new Vector3(scale, scale, 1.0f));
        }

        private void EndGUIScaling()
        {
            GUI.matrix = Matrix4x4.identity;
        }

        private void OnGUI()
        {
            InitializeGUIStyles();
            BeginGUIScaling();

            switch (currentUIState)
            {
                case SimulationUIState.MainMenu:
                    DrawMainMenu();
                    break;

                case SimulationUIState.PreFlightChecklist:
                    DrawPreFlightChecklistModal();
                    break;

                case SimulationUIState.InFlight:
                    DrawInFlightUI();
                    if (survivalSystem != null && survivalSystem.isCatastropheActive)
                    {
                        DrawCatastropheAlarmSequence();
                    }
                    else if (survivalSystem != null && survivalSystem.isMissionFailed)
                    {
                        DrawMissionFailureModal();
                    }
                    break;

                case SimulationUIState.Paused:
                    DrawInFlightUI();
                    DrawPauseMenu();
                    break;
            }

            EndGUIScaling();
        }

        /// <summary>
        /// Centro de Mando de Navegación Espacial con animaciones de telemetría, 12 misiones prefijadas seguras (4x3),
        /// Astillero 3D con previsualización giratoria en vivo y Planificador visual interactivo de rutas.
        /// </summary>
        private void DrawMainMenu()
        {
            // En Pestaña 1 (Astillero 3D) y Pestaña 2 (Mapa 2D Real) dejamos el visor abierto y transparente
            if (mainMenuTab == 0)
            {
                GUI.DrawTexture(new Rect(0, 0, 1920, 1080), texVignette);
            }

            float panelW = 1820f;
            float panelH = 990f;
            float panelX = (1920f - panelW) * 0.5f;
            float panelY = (1080f - panelH) * 0.5f;

            // Marco de cabecera animado de Centro de Mando
            GUI.Box(new Rect(panelX, panelY, panelW, 134f), "", panelBoxStyle);

            // Línea de escaneo holográfica animada en la parte superior del panel
            float scanProgress = (Time.unscaledTime * 0.28f) % 1.0f;
            float scanW = 340f;
            float scanX = panelX + scanProgress * (panelW - scanW);
            GUI.DrawTexture(new Rect(panelX, panelY, panelW, 3f), texPanelAccent);
            GUI.DrawTexture(new Rect(scanX, panelY, scanW, 4f), texBarCyan);

            // Título y barra de estado vivo con LED pulsante
            bool pulseOn = Mathf.Sin(Time.unscaledTime * 4.5f) > 0f;
            string ledColor = pulseOn ? "#35FF99" : "#158855";
            GUILayout.BeginArea(new Rect(panelX + 24f, panelY + 12f, panelW - 48f, 68f));
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("🚀 CENTRO DE MANDO ASTRODINÁMICO — SIMULADOR ALCUBIERRE", titleStyle);
            GUILayout.Label("Laboratorio 3D de Propulsión Espacial • Mecánica Newtoniana • Relatividad Especial • Métrica Warp", subtitleStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(380));
            GUILayout.Space(8);
            GUILayout.Label($"<color={ledColor}>●</color> <b>SISTEMAS EN LÍNEA</b> | <b>Misiones Seguras:</b> <color=cyan>12</color>", smallStyle);
            GUILayout.Label($"<b>Nave Activa:</b> <color=#66E6FF>{shipConfig.rocketType}</color> | <b>Destino:</b> <color=#FFD166>{targetBody?.bodyName}</color>", smallStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Pestañas de Navegación Principales
            GUILayout.BeginArea(new Rect(panelX + 24f, panelY + 84f, panelW - 48f, 44f));
            GUILayout.BeginHorizontal();
            GUI.color = (mainMenuTab == 0) ? new Color(0.25f, 0.95f, 1f) : new Color(0.75f, 0.82f, 0.92f);
            if (GUILayout.Button("🚀 1. MISIONES PREFIJADAS SEGURAS (12 Vuelos • 4x3)", buttonSecondaryStyle, GUILayout.Height(38))) mainMenuTab = 0;
            GUILayout.Space(10);
            GUI.color = (mainMenuTab == 1) ? new Color(0.30f, 1f, 0.65f) : new Color(0.75f, 0.82f, 0.92f);
            if (GUILayout.Button("🛠️ 2. ASTILLERO 3D EN VIVO (Ensamblaje & Previsualización)", buttonSecondaryStyle, GUILayout.Height(38))) mainMenuTab = 1;
            GUILayout.Space(10);
            GUI.color = (mainMenuTab == 2) ? new Color(1f, 0.78f, 0.30f) : new Color(0.75f, 0.82f, 0.92f);
            if (GUILayout.Button("🗺️ 3. PLANIFICADOR & MAPA DE RUTA INTERACTIVO", buttonSecondaryStyle, GUILayout.Height(38))) mainMenuTab = 2;
            GUI.color = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            float colY = panelY + 144f;
            float colH = panelH - 154f;

            if (mainMenuTab == 0)
            {
                // =========================================================================
                // PESTAÑA 0: 12 MISIONES PREFIJADAS SEGURAS EN 3 COLUMNAS COMPARATIVAS
                // =========================================================================
                GUI.Box(new Rect(panelX, colY, panelW, colH), "", panelBoxStyle);

                float gap = 18f;
                float colW = (panelW - 48f - gap * 2f) / 3f;
                float cardAreaH = colH - 118f;

                // COLUMNA 1: PROPULSIÓN QUÍMICA (4 DESTINOS CERCANOS)
                float c1X = panelX + 24f;
                GUI.DrawTexture(new Rect(c1X, colY + 14f, colW, 4f), texBarYellow);
                GUILayout.BeginArea(new Rect(c1X, colY + 22f, colW, cardAreaH));
                GUI.color = new Color(1f, 0.75f, 0.25f);
                GUILayout.Label("<b>🚀 PROPULSIÓN QUÍMICA (LOX/LH2)</b>", headerStyle);
                GUI.color = Color.white;
                GUILayout.Label("<i>Cohete vertical Al-Li 2195 • Tsiolkovsky • Destinos cercanos</i>", smallStyle);
                GUILayout.Space(8);
                DrawCompactMissionCard(1, PropulsionMode.Chemical, "Luna", "🌙 Tierra ➔ Luna (Referencia)", "Aterrizaje lunar • Al-Li + Blindaje 5cm • Corredor Seguro", new Color(1f, 0.72f, 0.25f));
                DrawCompactMissionCard(2, PropulsionMode.Chemical, "Venus", "💛 Tierra ➔ Venus", "Atmósfera sulfúrica densa • PICA-X 50mm • Hohmann", new Color(1f, 0.78f, 0.35f));
                DrawCompactMissionCard(3, PropulsionMode.Chemical, "Marte", "🔴 Tierra ➔ Marte", "Aterrizaje marciano • PICA-X 50mm • Blindaje 10cm", new Color(1f, 0.52f, 0.28f));
                DrawCompactMissionCard(4, PropulsionMode.Chemical, "Ceres", "☄️ Tierra ➔ Asteroides (Ceres)", "Deflector ISM ON • Blindaje 10cm • Exploración rocosa", new Color(0.95f, 0.65f, 0.32f));
                GUILayout.EndArea();

                // COLUMNA 2: ANTIMATERIA RELATIVISTA (4 DESTINOS LEJANOS)
                float c2X = c1X + colW + gap;
                GUI.DrawTexture(new Rect(c2X, colY + 14f, colW, 4f), texAlertAmber);
                GUILayout.BeginArea(new Rect(c2X, colY + 22f, colW, cardAreaH));
                GUI.color = new Color(0.85f, 0.45f, 1f);
                GUILayout.Label("<b>⚛️ ANTIMATERIA RELATIVISTA (Beam-Core)</b>", headerStyle);
                GUI.color = Color.white;
                GUILayout.Label("<i>Valkyrie Tungsteno HTS • 0.20c–0.35c • Blindaje 10cm + ISM ON</i>", smallStyle);
                GUILayout.Space(8);
                DrawCompactMissionCard(5, PropulsionMode.Antimatter, "Luna", "🌙 Tierra ➔ Luna (Referencia)", "Comparativa relativista • Órbita lunar en segundos", new Color(0.82f, 0.50f, 1f));
                DrawCompactMissionCard(6, PropulsionMode.Antimatter, "Júpiter", "🪐 Tierra ➔ Júpiter (Coloso)", "Inserción orbital • Protección magnetosfera joviana", new Color(0.88f, 0.48f, 1f));
                DrawCompactMissionCard(7, PropulsionMode.Antimatter, "Saturno", "💍 Tierra ➔ Saturno (Anillos)", "Órbita sobre anillos 3D • Deflector ISM activo", new Color(0.92f, 0.55f, 1f));
                DrawCompactMissionCard(8, PropulsionMode.Antimatter, "Urano", "💠 Tierra ➔ Urano (Gigante Helado)", "Sistema Solar exterior • UHTC 100mm + Blindaje 10cm", new Color(0.68f, 0.58f, 1f));
                GUILayout.EndArea();

                // COLUMNA 3: CURVATURA ALCUBIERRE WARP (4 DESTINOS EXTREMOS)
                float c3X = c2X + colW + gap;
                GUI.DrawTexture(new Rect(c3X, colY + 14f, colW, 4f), texBarCyan);
                GUILayout.BeginArea(new Rect(c3X, colY + 22f, colW, cardAreaH));
                GUI.color = new Color(0.20f, 0.96f, 1f);
                GUILayout.Label("<b>🌌 CURVATURA ALCUBIERRE (Warp 10c–1000c)</b>", headerStyle);
                GUI.color = Color.white;
                GUILayout.Label("<i>IXS Enterprise Casimir • 0.00g • Deflexión geodésica + ISM ON</i>", smallStyle);
                GUILayout.Space(8);
                DrawCompactMissionCard(9, PropulsionMode.WarpDrive, "Luna", "🌙 Tierra ➔ Luna (Referencia 10c)", "Comparativa Warp • 0.00g inercial • dτ = dt exacto", new Color(0.20f, 0.95f, 1f));
                DrawCompactMissionCard(10, PropulsionMode.WarpDrive, "Neptuno", "🔵 Tierra ➔ Neptuno (10c)", "Borde del Sistema Solar • Inserción orbital segura", new Color(0.25f, 0.85f, 1f));
                DrawCompactMissionCard(11, PropulsionMode.WarpDrive, "Próxima", "⭐ Tierra ➔ Próxima Centauri (10c)", "Viaje interestelar 4.24 años luz • Sin riesgo de radiación", new Color(0.30f, 1f, 0.88f));
                DrawCompactMissionCard(12, PropulsionMode.WarpDrive, "Sagitario", "🕳️ Centro Galáctico (1000c)", "26,670 años luz • Sagitario A* • Blindaje Casimir completo", new Color(0.45f, 0.92f, 1f));
                GUILayout.EndArea();

                // Barra inferior de estado y lanzamiento rápido
                float footY = colY + colH - 86f;
                GUI.Box(new Rect(panelX + 24f, footY, panelW - 48f, 72f), "", telemetryCardStyle);
                GUILayout.BeginArea(new Rect(panelX + 38f, footY + 10f, panelW - 76f, 52f));
                GUILayout.BeginHorizontal();
                if (targetBody != null)
                {
                    FlightCalculation cNow = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage);
                    GUILayout.Label(
                        $"<b>Misión Seleccionada:</b> <color=cyan>{originBodyName} ➔ {targetBody.bodyName}</color> | <b>Modo:</b> {selectedPropulsion}\n" +
                        $"<b>Tiempo Real (1x):</b> <color=yellow>{SpaceConstants.FormatTime(cNow.travelTimeEarthSeconds)}</color> | <b>Blindaje:</b> {shipConfig.GetShieldThicknessCm()} cm | <b>Estado:</b> <color=lime>PRECALIBRADO SEGURO</color>",
                        bodyStyle, GUILayout.Width(1050));
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("🛠️ Astillero 3D", buttonSecondaryStyle, GUILayout.Width(175), GUILayout.Height(46))) mainMenuTab = 1;
                GUILayout.Space(8);
                GUI.color = new Color(0.22f, 1f, 0.62f);
                if (GUILayout.Button("▶ DESPEGAR AHORA", buttonPrimaryStyle, GUILayout.Width(250), GUILayout.Height(46)))
                {
                    StartCustomSimulation();
                }
                GUI.color = Color.white;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else if (mainMenuTab == 1)
            {
                // =========================================================================
                // PESTAÑA 1: ASTILLERO 3D EN VIVO (PREVISUALIZACIÓN 3D GIRATORIA AL CENTRO)
                // =========================================================================
                float sideW = 490f;
                float centerX = panelX + sideW + 14f;
                float centerW = panelW - (sideW * 2f) - 28f;

                // PANEL IZQUIERDO: Arquitectura, Combustible y Chasis
                GUI.Box(new Rect(panelX, colY, sideW, colH), "", panelBoxStyle);
                GUILayout.BeginArea(new Rect(panelX + 18f, colY + 14f, sideW - 36f, colH - 24f));

                GUILayout.Label("<b>1. ARQUITECTURA DE NAVE (ACTUALIZA RENDER 3D):</b>", headerStyle);
                GUILayout.Space(4);
                bool isChemRock = (shipConfig.rocketType == RocketArchitecture.ChemicalRocket);
                bool isAntiRock = (shipConfig.rocketType == RocketArchitecture.AntimatterRocket);
                bool isWarpRock = (shipConfig.rocketType == RocketArchitecture.WarpDriveShip);

                GUI.color = isChemRock ? Color.cyan : Color.white;
                if (GUILayout.Button("🚀 Cohete Químico Vertical (LOX/LH2)", buttonSecondaryStyle, GUILayout.Height(36)))
                {
                    shipConfig.rocketType = RocketArchitecture.ChemicalRocket;
                    selectedPropulsion = PropulsionMode.Chemical;
                    shipConfig.fuelType = FuelType.ChemicalCriogenic;
                    shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                    shipConfig.shieldThickness = ShieldThickness.Reinforced_5cm;
                    shipConfig.thermalProtection = ThermalProtectionSystem.CeramicTiles_25mm;
                    shipConfig.fuelLoadingPercentage = 115f;
                }
                GUI.color = isAntiRock ? Color.cyan : Color.white;
                if (GUILayout.Button("⚛️ Viga Valkyrie Antimateria (Penning Sellado)", buttonSecondaryStyle, GUILayout.Height(36)))
                {
                    shipConfig.rocketType = RocketArchitecture.AntimatterRocket;
                    selectedPropulsion = PropulsionMode.Antimatter;
                    shipConfig.fuelType = FuelType.AntimatterPlasma;
                    shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.fuelLoadingPercentage = 120f;
                }
                GUI.color = isWarpRock ? Color.cyan : Color.white;
                if (GUILayout.Button("🌌 IXS Enterprise Alcubierre (Anillos Casimir)", buttonSecondaryStyle, GUILayout.Height(36)))
                {
                    shipConfig.rocketType = RocketArchitecture.WarpDriveShip;
                    selectedPropulsion = PropulsionMode.WarpDrive;
                    shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                    shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                    shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                    shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                    shipConfig.fuelLoadingPercentage = 100f;
                }
                GUI.color = Color.white;

                GUILayout.Space(12);
                GUILayout.Label("<b>2. PROPELENTE EMBARCADO:</b>", headerStyle);
                GUI.color = (shipConfig.fuelType == FuelType.ChemicalCriogenic) ? Color.cyan : Color.white;
                if (GUILayout.Button("💧 Criogénico LOX/LH2 (452 s Isp)", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.fuelType = FuelType.ChemicalCriogenic;
                GUI.color = (shipConfig.fuelType == FuelType.AntimatterPlasma) ? Color.cyan : Color.white;
                if (GUILayout.Button("⚡ Plasma Antimateria p-p̄ (187 MeV)", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.fuelType = FuelType.AntimatterPlasma;
                GUI.color = (shipConfig.fuelType == FuelType.ExoticCasimirVacuum) ? Color.cyan : Color.white;
                if (GUILayout.Button("🔷 Vacío Cuántico Casimir (ρ < 0)", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.fuelType = FuelType.ExoticCasimirVacuum;
                GUI.color = Color.white;

                GUILayout.Space(12);
                GUILayout.Label("<b>3. MATERIAL ESTRUCTURAL DEL CASCO:</b>", headerStyle);
                GUI.color = (shipConfig.materialTier == ShipMaterialTier.Tier1_Aerospace_AlLi) ? Color.cyan : Color.white;
                if (GUILayout.Button("🚀 Tier 1: Aleación Al-Li 2195 & CFRP", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.materialTier = ShipMaterialTier.Tier1_Aerospace_AlLi;
                GUI.color = (shipConfig.materialTier == ShipMaterialTier.Tier2_Shielded_TungstenHTS) ? Color.cyan : Color.white;
                if (GUILayout.Button("⚛️ Tier 2: Tungsteno, Berilio & HTS", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.materialTier = ShipMaterialTier.Tier2_Shielded_TungstenHTS;
                GUI.color = (shipConfig.materialTier == ShipMaterialTier.Tier3_Metamaterial_Casimir) ? Color.cyan : Color.white;
                if (GUILayout.Button("🌌 Tier 3: Metamaterial Hiperbólico Casimir", buttonSecondaryStyle, GUILayout.Height(32))) shipConfig.materialTier = ShipMaterialTier.Tier3_Metamaterial_Casimir;
                GUI.color = Color.white;

                GUILayout.Space(10);
                MaterialProperties curProps = ShipConfiguration.GetProperties(shipConfig.materialTier);
                GUILayout.Box($"<b>Chasis:</b> <color=cyan>{curProps.name}</color>\n" +
                              $"<b>Masa Base:</b> {curProps.baseDryMassKg:N0} kg | <b>Atenuación Gamma:</b> {(curProps.gammaShieldFactor * 100f):F1}%\n" +
                              $"<b>Disipación Térmica:</b> {(curProps.thermalDissipationRating * 100f):F0}% | <b>Tracción:</b> {curProps.tensileYieldStrengthMPa:N0} MPa",
                              presetCardStyle, GUILayout.Height(90));
                GUILayout.EndArea();

                // VISOR CENTRAL TRANSPARENTE (RENDER 3D GIRATORIO EN TIEMPO REAL)
                GUI.DrawTexture(new Rect(centerX, colY, centerW, 3f), texBarCyan);
                GUI.DrawTexture(new Rect(centerX, colY + colH - 3f, centerW, 3f), texBarCyan);
                GUI.Box(new Rect(centerX + 16f, colY + 14f, centerW - 32f, 44f), "", telemetryCardStyle);
                GUI.Label(new Rect(centerX + 28f, colY + 23f, centerW - 56f, 28f),
                    $"<b>🛸 PREVISUALIZACIÓN 3D EN TIEMPO REAL (ROTACIÓN ORBITAL 360°) — <color=cyan>{shipConfig.rocketType}</color></b>", bodyStyle);

                GUI.Box(new Rect(centerX + 16f, colY + colH - 76f, centerW - 32f, 62f), "", telemetryCardStyle);
                GUI.Label(new Rect(centerX + 28f, colY + colH - 68f, centerW - 56f, 48f),
                    $"<b>Masa Seca Total:</b> <color=cyan>{shipConfig.GetTotalDryMassKg():N0} kg</color>  |  <b>Blindaje HVL:</b> {shipConfig.GetShieldThicknessCm()} cm  |  <b>TPS:</b> {shipConfig.GetThermalProtectionThicknessMm()} mm\n" +
                    $"<i>Cambia la arquitectura, material o combustible en los paneles laterales para actualizar la configuración de la nave.</i>", smallStyle);

                // PANEL DERECHO: TPS, Blindaje, Combustible y Diagnóstico
                float rightX = centerX + centerW + 14f;
                GUI.Box(new Rect(rightX, colY, sideW, colH), "", panelBoxStyle);
                GUILayout.BeginArea(new Rect(rightX + 18f, colY + 14f, sideW - 36f, colH - 24f));

                GUILayout.Label("<b>4. PROTECCIÓN TÉRMICA (TPS):</b>", headerStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(shipConfig.thermalProtection == ThermalProtectionSystem.None_0mm, "0 mm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.thermalProtection = ThermalProtectionSystem.None_0mm;
                if (GUILayout.Toggle(shipConfig.thermalProtection == ThermalProtectionSystem.CeramicTiles_25mm, "25 mm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.thermalProtection = ThermalProtectionSystem.CeramicTiles_25mm;
                if (GUILayout.Toggle(shipConfig.thermalProtection == ThermalProtectionSystem.PICAX_Ablative_50mm, "50 mm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.thermalProtection = ThermalProtectionSystem.PICAX_Ablative_50mm;
                if (GUILayout.Toggle(shipConfig.thermalProtection == ThermalProtectionSystem.UHTC_HafniumCarbide_100mm, "100 mm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.thermalProtection = ThermalProtectionSystem.UHTC_HafniumCarbide_100mm;
                GUILayout.EndHorizontal();

                GUILayout.Space(10);
                GUILayout.Label("<b>5. BLINDAJE DE RADIACIÓN (HVL):</b>", headerStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(shipConfig.shieldThickness == ShieldThickness.None_0cm, "0 cm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.shieldThickness = ShieldThickness.None_0cm;
                if (GUILayout.Toggle(shipConfig.shieldThickness == ShieldThickness.Standard_2_5cm, "2.5 cm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.shieldThickness = ShieldThickness.Standard_2_5cm;
                if (GUILayout.Toggle(shipConfig.shieldThickness == ShieldThickness.Reinforced_5cm, "5 cm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.shieldThickness = ShieldThickness.Reinforced_5cm;
                if (GUILayout.Toggle(shipConfig.shieldThickness == ShieldThickness.Heavy_10cm, "10 cm", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.shieldThickness = ShieldThickness.Heavy_10cm;
                GUILayout.EndHorizontal();

                GUILayout.Space(12);
                double totalDry = shipConfig.GetTotalDryMassKg();
                FlightCalculation calcForTarget = (targetBody != null)
                    ? PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, totalDry, 100f)
                    : default;
                double nominalFuel = calcForTarget.fuelMassKg;

                GUILayout.Label(selectedPropulsion == PropulsionMode.WarpDrive ? "<b>6. BANCO DE ENERGÍA CASIMIR:</b>" : "<b>6. CARGA DE PROPELENTE (%):</b>", headerStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>{shipConfig.fuelLoadingPercentage:F0}%</b>", bodyStyle, GUILayout.Width(60));
                shipConfig.fuelLoadingPercentage = GUILayout.HorizontalSlider(shipConfig.fuelLoadingPercentage, 20f, 250f);
                GUILayout.EndHorizontal();

                Rect gaugeRect = GUILayoutUtility.GetRect(sideW - 50f, 14f);
                GUI.DrawTexture(gaugeRect, texPanelAccent);
                float fillW = (gaugeRect.width * (shipConfig.fuelLoadingPercentage / 250f));
                GUI.DrawTexture(new Rect(gaugeRect.x, gaugeRect.y, fillW, gaugeRect.height), (shipConfig.fuelLoadingPercentage <= 130f) ? texBarGreen : ((shipConfig.fuelLoadingPercentage <= 180f) ? texBarYellow : texBarRed));

                CompatibilityVerdict verdict = shipConfig.EvaluateCompatibility(selectedPropulsion, targetBody?.distanceFromEarthKm ?? 1000000.0, nominalFuel);
                GUI.color = verdict.fuelStatusColor;
                GUILayout.Label($"<b>{verdict.fuelVerdict}</b>", smallStyle);
                GUI.color = Color.white;

                GUILayout.Space(10);
                GUILayout.Label("<b>7. DIAGNÓSTICO DEL ASTILLERO:</b>", headerStyle);
                GUI.color = verdict.hasCriticalRisk ? new Color(1f, 0.3f, 0.3f) : (verdict.hasWarning ? new Color(1f, 0.85f, 0.25f) : new Color(0.25f, 1f, 0.55f));
                GUILayout.Box($"<b>{verdict.title}</b>\n\n{verdict.detailedReport}", presetCardStyle, GUILayout.Height(145));
                GUI.color = Color.white;

                GUILayout.FlexibleSpace();
                GUI.color = verdict.hasCriticalRisk ? new Color(1f, 0.35f, 0.35f) : new Color(0.22f, 1f, 0.62f);
                string launchLabel = verdict.hasCriticalRisk ? "⛔ PROBAR CON RIESGO CRÍTICO" : "▶ LANZAR NAVE EN CABINA 3D";
                if (GUILayout.Button(launchLabel, buttonPrimaryStyle, GUILayout.Height(48)))
                {
                    StartCustomSimulation();
                }
                GUI.color = Color.white;
                GUILayout.Space(8);
                if (GUILayout.Button("🗺️ Ir al Planificador & Mapa de Ruta ➔", buttonSecondaryStyle, GUILayout.Height(36)))
                {
                    mainMenuTab = 2;
                }
                GUILayout.EndArea();
            }
            else
            {
                // =========================================================================
                // PESTAÑA 2: PLANIFICADOR SOBRE EL MAPA 2D REAL EN VIVO (SIN PIXELADO)
                // =========================================================================
                float leftColW = 430f;
                GUI.Box(new Rect(panelX, colY, leftColW, colH), "", panelBoxStyle);
                GUILayout.BeginArea(new Rect(panelX + 16f, colY + 14f, leftColW - 32f, colH - 24f));
                GUILayout.Label("<b>🎯 DESTINOS ASTRONÓMICOS</b>", headerStyle);
                GUILayout.Label("<i>Rocosos: Aterrizaje  •  Gaseosos/Estrellas: Órbita</i>", smallStyle);
                GUILayout.Space(6);

                destScrollPos = GUILayout.BeginScrollView(destScrollPos, GUILayout.Height(colH - 80f));
                for (int i = 0; i < celestialBodies.Count; i++)
                {
                    var body = celestialBodies[i];
                    bool isSel = (i == selectedDestinationIndex);
                    string icon = body.canLandOnSurface ? "🪐" : (body.category == BodyCategory.Star || body.category == BodyCategory.InterstellarStar ? "⭐" : "🌀");
                    string shortName = body.bodyName.Length > 24 ? body.bodyName.Substring(0, 22) + "…" : body.bodyName;
                    GUI.color = isSel ? Color.cyan : Color.white;
                    if (GUILayout.Button($"{(isSel ? "▶ " : "")}{icon} {shortName}", buttonSecondaryStyle, GUILayout.Height(34)))
                    {
                        isPresetMissionActive = false;
                        SetDestination(i);
                        if (spaceCamera != null)
                        {
                            float focusZoom = body.distanceFromEarthKm < 1e6 ? 6.5f : (body.realDistanceAU < 45.0 ? 45f : 135f);
                            spaceCamera.CenterOnPosition(body.transform.position, focusZoom);
                        }
                    }
                    GUI.color = Color.white;
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();

                // VISOR DERECHO TRANSPARENTE SOBRE EL MAPA 2D REAL + BARRA DE CONTROL INFERIOR
                float rightColX = panelX + leftColW + 16f;
                float rightColW = panelW - leftColW - 16f;
                float bottomPanelH = (shipConfig.routeProfile == RouteProfile.CustomManualWaypoint) ? 280f : 230f;
                float liveMapH = colH - bottomPanelH - 12f;

                // Marco limpio del Visor Real del Mapa 2D (transparente al centro para ver los planetas 3D y órbitas elípticas!)
                GUI.DrawTexture(new Rect(rightColX, colY, rightColW, 3f), texBarCyan);
                GUI.DrawTexture(new Rect(rightColX, colY + liveMapH - 3f, rightColW, 3f), texBarCyan);
                GUI.Box(new Rect(rightColX + 12f, colY + 10f, rightColW - 24f, 40f), "", telemetryCardStyle);
                GUILayout.BeginArea(new Rect(rightColX + 22f, colY + 15f, rightColW - 44f, 30f));
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>🗺️ MAPA 2D EN VIVO — Destino:</b> <color=cyan>{targetBody?.bodyName}</color>", smallStyle, GUILayout.Width(420));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("🌍 Tierra–Luna", buttonSecondaryStyle, GUILayout.Width(130), GUILayout.Height(26)))
                    if (spaceCamera != null && earthBody != null) spaceCamera.SetMode(CameraFollowMode.FocusEarth, earthBody.transform, 5.5f);
                if (GUILayout.Button("☀️ Sist. Solar", buttonSecondaryStyle, GUILayout.Width(125), GUILayout.Height(26)))
                    if (spaceCamera != null && sunBody != null) spaceCamera.SetMode(CameraFollowMode.FocusSun, sunBody.transform, 54f);
                if (GUILayout.Button("🌌 Interestelar", buttonSecondaryStyle, GUILayout.Width(130), GUILayout.Height(26)))
                    if (spaceCamera != null) spaceCamera.CenterOnPosition(new Vector3(135f, 0f, 0f), 145f);
                GUILayout.EndHorizontal();
                GUILayout.EndArea();

                // Panel inferior de Perfil de Ruta, Datos y Lanzamiento
                float botY = colY + liveMapH + 12f;
                GUI.Box(new Rect(rightColX, botY, rightColW, bottomPanelH), "", panelBoxStyle);
                GUILayout.BeginArea(new Rect(rightColX + 18f, botY + 12f, rightColW - 36f, bottomPanelH - 20f));

                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Perfil de Ruta:</b>", smallStyle, GUILayout.Width(115), GUILayout.Height(30));
                if (GUILayout.Toggle(shipConfig.routeProfile == RouteProfile.DirectMaximumBurn, "⚡ Directa", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.routeProfile = RouteProfile.DirectMaximumBurn;
                if (GUILayout.Toggle(shipConfig.routeProfile == RouteProfile.HohmannElliptic, "🔄 Hohmann", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.routeProfile = RouteProfile.HohmannElliptic;
                if (GUILayout.Toggle(shipConfig.routeProfile == RouteProfile.SafeShieldedCorridor, "🛡️ Seguro", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.routeProfile = RouteProfile.SafeShieldedCorridor;
                if (GUILayout.Toggle(shipConfig.routeProfile == RouteProfile.GravityAssistSlingshot, "🪐 Slingshot", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.routeProfile = RouteProfile.GravityAssistSlingshot;
                if (GUILayout.Toggle(shipConfig.routeProfile == RouteProfile.CustomManualWaypoint, "✏️ Bezier", buttonSecondaryStyle, GUILayout.Height(30))) shipConfig.routeProfile = RouteProfile.CustomManualWaypoint;
                GUILayout.EndHorizontal();

                if (shipConfig.routeProfile == RouteProfile.CustomManualWaypoint)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"Curvatura: <b>{shipConfig.manualArcHeight:F1} UA</b>", smallStyle, GUILayout.Width(145));
                    shipConfig.manualArcHeight = GUILayout.HorizontalSlider(shipConfig.manualArcHeight, -25f, 25f, GUILayout.Width(320));
                    GUILayout.Space(18);
                    GUILayout.Label($"Inflexión: <b>{shipConfig.manualInflectionT:F2}</b>", smallStyle, GUILayout.Width(105));
                    shipConfig.manualInflectionT = GUILayout.HorizontalSlider(shipConfig.manualInflectionT, 0.05f, 0.95f, GUILayout.Width(240));
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(8);
                if (targetBody != null)
                {
                    FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage);
                    GUILayout.Box(
                        $"<b>{originBodyName} ➔ <color=cyan>{targetBody.bodyName}</color></b>  |  <b>Dist:</b> {SpaceConstants.FormatDistance(targetBody.distanceFromEarthKm)}  |  <b>Modo:</b> {(targetBody.canLandOnSurface ? "Aterrizaje en Superficie" : "Inserción Orbital")}\n" +
                        $"<b>Tiempo Real (1x):</b> <color=yellow>{SpaceConstants.FormatTime(calc.travelTimeEarthSeconds)}</color>  |  <b>Tiempo Nave (τ):</b> {SpaceConstants.FormatTime(calc.travelTimeShipSeconds)}  |  <b>Vel:</b> {calc.maxVelocityKms:N0} km/s  |  <b>γ =</b> {calc.lorentzGamma:F4}",
                        presetCardStyle, GUILayout.Height(64));
                }

                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("🗺️ VER MAPA 2D PANTALLA COMPLETA (V)", buttonSecondaryStyle, GUILayout.Height(44)))
                {
                    currentPerspective = ViewPerspective.TacticalMap2D;
                    currentUIState = SimulationUIState.InFlight;
                    ApplyPerspective();
                }
                GUILayout.Space(12);
                GUI.color = new Color(0.22f, 1f, 0.62f);
                if (GUILayout.Button("▶ INICIAR MISIÓN EN CABINA 3D", buttonPrimaryStyle, GUILayout.Height(44)))
                {
                    currentPerspective = ViewPerspective.CockpitPOV3D;
                    StartCustomSimulation();
                }
                GUI.color = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.EndArea();
            }
        }

        private void DrawCompactMissionCard(int presetNum, PropulsionMode mode, string destKeyword, string title, string subtitle, Color accentColor)
        {
            int idx = FindDestinationIndex(destKeyword, 0);
            double distKm = (celestialBodies != null && idx >= 0 && idx < celestialBodies.Count) ? celestialBodies[idx].distanceFromEarthKm : 384400.0;
            FlightCalculation calc = PropulsionPhysics.CalculateTrip(mode, distKm);
            string speedTag = calc.velocityFractionC >= 1.0 ? $"{calc.velocityFractionC:F0}c" : (calc.velocityFractionC >= 0.01 ? $"{(calc.velocityFractionC * 100.0):F0}% c" : $"{calc.maxVelocityKms:F0} km/s");

            GUILayout.BeginVertical(presetCardStyle, GUILayout.Height(148));
            GUILayout.BeginHorizontal();
            GUI.color = accentColor;
            GUILayout.Label($"<b>{title}</b>", presetTitleStyle, GUILayout.Height(24));
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Label($"<size=11><color=#B8CCDF>{subtitle}</color></size>", smallStyle, GUILayout.Height(22));
            GUILayout.Label($"<b>Dist:</b> {SpaceConstants.FormatDistance(distKm)}  |  <b>Vel:</b> <color=cyan>{speedTag}</color>", smallStyle, GUILayout.Height(22));
            GUILayout.Label($"<b>Tiempo Real (1x):</b> <color=#FFE066>{SpaceConstants.FormatTime(calc.travelTimeEarthSeconds)}</color>", smallStyle, GUILayout.Height(22));

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Seleccionar", buttonSecondaryStyle, GUILayout.Height(28)))
            {
                ApplyPresetConfiguration(presetNum);
            }
            GUILayout.Space(6);
            GUI.color = accentColor;
            if (GUILayout.Button("▶ LANZAR", buttonPrimaryStyle, GUILayout.Width(130), GUILayout.Height(28)))
            {
                LoadPresetSimulation(presetNum);
            }
            GUI.color = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        /// <summary>
        /// Interfaz activa en pantalla durante el vuelo (Top bar, barra de tiempo centrada, telemetría y controles contextuales).
        /// </summary>
        private void DrawInFlightUI()
        {
            // Barra superior fija de navegación
            GUI.Box(new Rect(0, 0, 1920, 52), "", panelBoxStyle);
            GUILayout.BeginArea(new Rect(25, 8, 1870, 40));
            GUILayout.BeginHorizontal();

            GUILayout.Label($"<b>🚀 MISIÓN:</b> {originBodyName} ➔ <color=cyan>{targetBody?.bodyName}</color> | <b>Modo:</b> {selectedPropulsion} | <b>Progreso:</b> {(flightProgress * 100f):F1}% | <b>Estado:</b> {flightStatus}", bodyStyle, GUILayout.Height(34));
            GUILayout.FlexibleSpace();

            string viewLabel = (currentPerspective == ViewPerspective.CockpitPOV3D)
                ? "🗺️ Abrir Mapa 2D (V)"
                : "💺 Entrar a Cabina 3D (V)";
            if (GUILayout.Button(viewLabel, buttonSecondaryStyle, GUILayout.Width(195), GUILayout.Height(34)))
            {
                TogglePerspective();
            }

            if (GUILayout.Button(isPaused ? "▶ Reanudar (Espacio)" : "⏸ Pausa (Espacio)", buttonSecondaryStyle, GUILayout.Width(170), GUILayout.Height(34)))
            {
                currentUIState = (currentUIState == SimulationUIState.Paused) ? SimulationUIState.InFlight : SimulationUIState.Paused;
                isPaused = (currentUIState == SimulationUIState.Paused);
            }

            string hudToggleLabel = (currentPerspective == ViewPerspective.CockpitPOV3D)
                ? (showFloatingExtraHUD ? "📊 HUD Extra: ON (H)" : "📊 HUD Extra: OFF (H)")
                : (showHUD ? "👁 Ocultar HUD (H)" : "👁 Ver HUD (H)");
            if (GUILayout.Button(hudToggleLabel, buttonSecondaryStyle, GUILayout.Width(165), GUILayout.Height(34)))
            {
                if (currentPerspective == ViewPerspective.CockpitPOV3D)
                    showFloatingExtraHUD = !showFloatingExtraHUD;
                else
                    showHUD = !showHUD;
            }

            GUI.color = new Color(1f, 0.8f, 0.4f);
            if (GUILayout.Button("🏠 Menú Principal", buttonSecondaryStyle, GUILayout.Width(150), GUILayout.Height(34)))
            {
                currentUIState = SimulationUIState.MainMenu;
                isPaused = true;
            }
            GUI.color = Color.white;

            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (!showHUD) return;

            // 1. Barra Central de Control Temporal Real (0.1x a 1Gx, Pausa y Rebobinado)
            DrawTimeControlsBar();

            // 2. Banner de Alerta: En Cabina 3D sólo emerge si hay Advertencia/Crítico/Fallo (lo nominal vive en las pantallas 3D de la nave)
            if (currentPerspective == ViewPerspective.TacticalMap2D || survivalSystem.currentAlert != AlertLevel.Nominal || showFloatingExtraHUD)
            {
                DrawAlertBanner();
            }

            // 3. Renderizado según perspectiva activa
            if (currentPerspective == ViewPerspective.CockpitPOV3D)
            {
                DrawCockpitPOVUI();
            }
            else
            {
                DrawTacticalMap2DUI();
            }

            // 4. Banner de llegada al destino con acceso directo a desembarco
            if (isMissionSuccessModalOpen && !survivalSystem.isMissionFailed)
            {
                DrawArrivalBanner();
            }

            // 5. Cuenta regresiva y anuncio de despegue cinemático
            if (launchCountdownTimer > 0f || launchBannerFadeTimer > 0f)
            {
                DrawLaunchCountdownOverlay();
            }
        }

        private void DrawArrivalBanner()
        {
            float w = 780f;
            float h = 112f;
            float x = (1920f - w) * 0.5f;
            float y = 152f;
            GUI.Box(new Rect(x, y, w, h), "", panelBoxStyle);
            GUI.DrawTexture(new Rect(x, y, w, 5), texAlertGreen);
            GUILayout.BeginArea(new Rect(x + 20, y + 12, w - 40, h - 22));
            GUILayout.Label($"<b>🎯 {flightStatus}</b>", headerStyle);
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            bool isOut = cockpitManager != null && cockpitManager.IsDisembarked;
            GUI.color = new Color(0.25f, 1f, 0.65f);
            string extLabel = isOut ? "🚀 Volver al Interior de la Nave (F)" : "🚪 Bajar a Explorar Nave / Superficie (F)";
            if (GUILayout.Button(extLabel, buttonPrimaryStyle, GUILayout.Height(36)))
            {
                if (cockpitManager != null)
                {
                    if (isOut) cockpitManager.BoardShip(false);
                    else cockpitManager.DisembarkShip();
                }
            }
            GUI.color = Color.white;
            if (GUILayout.Button("↺ Reiniciar en Tierra (R)", buttonSecondaryStyle, GUILayout.Width(210), GUILayout.Height(36)))
            {
                ResetToEarth();
            }
            if (GUILayout.Button("✖ Cerrar", buttonSecondaryStyle, GUILayout.Width(100), GUILayout.Height(36)))
            {
                isMissionSuccessModalOpen = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>
        /// Barra superior centrada para manipular la tasa de tiempo física real (0.1x a 1Gx), pausar, rebobinar o fregar la trayectoria.
        /// </summary>
        private void DrawTimeControlsBar()
        {
            GUI.Box(new Rect(180, 56, 1560, 48), "", telemetryCardStyle);
            GUILayout.BeginArea(new Rect(194, 61, 1532, 38));
            GUILayout.BeginHorizontal();

            // Botón Rebobinar
            GUI.color = isRewinding ? new Color(1f, 0.5f, 0.1f) : Color.white;
            string rewindText = isRewinding ? "⏪ REBOBINANDO" : "⏪ Rebobinar";
            if (GUILayout.Button(rewindText, buttonSecondaryStyle, GUILayout.Width(115), GUILayout.Height(30)))
            {
                isRewinding = !isRewinding;
                if (isRewinding) isFlying = true;
            }
            GUI.color = Color.white;

            // Botón Play / Pausa
            if (GUILayout.Button(isPaused ? "▶" : "⏸", buttonSecondaryStyle, GUILayout.Width(40), GUILayout.Height(30)))
            {
                isPaused = !isPaused;
                currentUIState = isPaused ? SimulationUIState.Paused : SimulationUIState.InFlight;
            }

            // Multiplicadores de tasa temporal física real (1x = 1s/s)
            double[] speeds = new double[] { 0.1, 1.0, 10.0, 100.0, 1000.0, 10000.0, 100000.0, 1000000.0, 10000000.0, 100000000.0, 1000000000.0 };
            for (int s = 0; s < speeds.Length; s++)
            {
                double sp = speeds[s];
                bool isCurSpeed = Math.Abs(timeWarpMultiplier - sp) < 0.01 * sp;
                GUI.color = isCurSpeed ? Color.cyan : Color.white;
                string lbl = CockpitDiegeticUI.FormatCompactMult(sp);
                if (GUILayout.Button(lbl, buttonSecondaryStyle, GUILayout.Width(54), GUILayout.Height(30)))
                {
                    timeWarpMultiplier = sp;
                }
            }
            GUI.color = Color.white;

            GUILayout.Space(8);
            GUILayout.Label($"<b>Tasa:</b> <color=cyan>{CockpitDiegeticUI.FormatTimeRate(timeWarpMultiplier)}</color>", smallStyle, GUILayout.Width(195));

            // Slider interactivo de scrubbing
            double totalEarth = GetPhysicalTotalDurationSeconds();
            float curProg = flightProgress;
            float scrubProg = GUILayout.HorizontalSlider(curProg, 0f, 1f, GUILayout.Width(165));
            if (Mathf.Abs(scrubProg - curProg) > 0.002f)
            {
                flightProgress = scrubProg;
                flightElapsedTimeEarth = totalEarth * scrubProg;
                FlightCalculation calcScrub = (targetBody != null)
                    ? PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm, shipConfig.GetTotalDryMassKg(), shipConfig.fuelLoadingPercentage)
                    : default;
                flightElapsedTimeShip = flightElapsedTimeEarth / Math.Max(1.0, calcScrub.lorentzGamma);
                if (targetBody != null)
                {
                    currentDistanceCoveredKm = targetBody.distanceFromEarthKm * scrubProg;
                    currentRemainingDistanceKm = targetBody.distanceFromEarthKm * (1.0 - scrubProg);
                }
            }

            GUILayout.Space(6);
            GUILayout.Label($"<b>{SpaceConstants.FormatTime(flightElapsedTimeEarth)} / {SpaceConstants.FormatTime(totalEarth)}</b> ({(flightProgress * 100f):F1}%)", smallStyle, GUILayout.Width(250));

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>
        /// Banner horizontal dinámico de alertas de supervivencia y salud del vehículo en tiempo real.
        /// </summary>
        private void DrawAlertBanner()
        {
            Texture2D bannerTex = texAlertGreen;
            Color bannerTextColor = Color.white;
            string alertMsg = "";

            if (survivalSystem.isMissionFailed || survivalSystem.currentAlert == AlertLevel.Failed)
            {
                bannerTex = texAlertRed;
                alertMsg = $"💥 FALLO CATASTRÓFICO: {survivalSystem.failureReason}";
            }
            else if (survivalSystem.currentAlert == AlertLevel.Critical)
            {
                bannerTex = texAlertRed;
                bool blink = (Mathf.Sin(Time.time * 8f) > 0f);
                bannerTextColor = blink ? Color.yellow : Color.white;
                alertMsg = $"🚨 ALERTA CRÍTICA: {survivalSystem.activeAlertMessage} — ¡RIESGO DE DESTRUCCIÓN O PÉRDIDA!";
            }
            else if (survivalSystem.currentAlert == AlertLevel.Warning)
            {
                bannerTex = texAlertAmber;
                alertMsg = $"⚠️ ADVERTENCIA: {survivalSystem.activeAlertMessage} — Operando cerca de límites estructurales.";
            }
            else
            {
                bannerTex = texAlertGreen;
                alertMsg = $"🟢 SISTEMAS NOMINALES | Casco: {survivalSystem.hullIntegrityPct:F0}% | Dosis: {survivalSystem.accumulatedRadiation_mSv:F2} mSv | Blindaje e integridad en márgenes óptimos.";
            }

            GUI.DrawTexture(new Rect(360, 110, 1200, 36), bannerTex);
            GUI.color = bannerTextColor;
            GUI.Label(new Rect(375, 115, 1170, 26), $"<b>{alertMsg}</b>", bodyStyle);
            GUI.color = Color.white;
        }

        /// <summary>
        /// Renderizado integrado de controles de la nave en el modo 3D POV.
        /// Las estadísticas principales se visualizan directamente en las pantallas 3D integradas de la nave;
        /// el panel flotante lateral sólo aparece si el usuario activa 'HUD Extra (H)'.
        /// </summary>
        private void DrawCockpitPOVUI()
        {
            if (showFloatingExtraHUD)
            {
                DrawFloatingExtraTelemetryCards();
            }

            bool isDisembarked = cockpitManager != null && cockpitManager.IsDisembarked;
            bool isMoving = cockpitManager != null && cockpitManager.IsFreeMoving;
            ShipZone curZone = cockpitManager != null ? cockpitManager.currentZone : ShipZone.Bridge;

            float dockH = !isAutopilotEnabled ? 134f : 96f;
            float dockY = 1072f - dockH;

            // Dock inferior compacto integrado de Mandos de Nave, Zonas, Desembarco y Piloto Auto/Manual
            GUI.Box(new Rect(90, dockY, 1740, dockH), "", telemetryCardStyle);
            GUILayout.BeginArea(new Rect(106, dockY + 6, 1708, dockH - 10));

            // FILA 1: Exploración de Zonas de la Nave, Movimiento Libre y Desembarco
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>🛸 ZONAS DE LA NAVE:</b>", smallStyle, GUILayout.Width(145), GUILayout.Height(32));

            string z2Label = selectedPropulsion switch
            {
                PropulsionMode.WarpDrive => "2. Observatorio Cuántico",
                PropulsionMode.Antimatter => "2. Corredor Radiológico",
                _ => "2. Módulo Habitacional"
            };
            string z3Label = selectedPropulsion switch
            {
                PropulsionMode.WarpDrive => "3. Anillos Casimir & Esclusa",
                PropulsionMode.Antimatter => "3. Reactor p-p̄ & Esclusa",
                _ => "3. Turbobombas & Esclusa"
            };

            GUI.color = (curZone == ShipZone.Bridge && !isDisembarked) ? Color.cyan : Color.white;
            if (GUILayout.Button("1. Puente de Mando", buttonSecondaryStyle, GUILayout.Width(175), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null) cockpitManager.VisitZone(ShipZone.Bridge);
            }

            GUI.color = (curZone == ShipZone.MidDeck && !isDisembarked) ? Color.cyan : Color.white;
            if (GUILayout.Button(z2Label, buttonSecondaryStyle, GUILayout.Width(210), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null) cockpitManager.VisitZone(ShipZone.MidDeck);
            }

            GUI.color = (curZone == ShipZone.Engineering && !isDisembarked) ? Color.cyan : Color.white;
            if (GUILayout.Button(z3Label, buttonSecondaryStyle, GUILayout.Width(220), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null) cockpitManager.VisitZone(ShipZone.Engineering);
            }

            GUILayout.Space(10);

            GUI.color = isMoving ? new Color(0.35f, 1f, 0.55f) : Color.white;
            string moveText = isMoving ? "🚶 Moverse: ACTIVO (Clic/WASD)" : "🚶 Moverse en Nave (M)";
            if (GUILayout.Button(moveText, buttonSecondaryStyle, GUILayout.Width(240), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null) cockpitManager.ToggleMoveMode();
            }

            GUI.color = isDisembarked ? new Color(1f, 0.72f, 0.25f) : new Color(0.25f, 0.92f, 1f);
            string disembarkText = isDisembarked ? "🚀 Subir a la Nave (F)" : "🚪 Bajar de la Nave (F)";
            if (GUILayout.Button(disembarkText, buttonPrimaryStyle, GUILayout.Width(210), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null)
                {
                    if (isDisembarked) cockpitManager.BoardShip(false);
                    else cockpitManager.DisembarkShip();
                }
            }

            GUI.color = Color.white;
            GUILayout.FlexibleSpace();
            string curZoneDesc = cockpitManager != null ? cockpitManager.GetCurrentZoneDisplayName() : "Puente";
            GUILayout.Label($"<b>Ubicación:</b> <color=cyan>{curZoneDesc}</color>", smallStyle, GUILayout.Width(250));
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            // FILA 2: Controles de Cabina, Piloto Automático/Manual y Subsistemas Integrados
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🔭 Vista Frontal", buttonSecondaryStyle, GUILayout.Width(135), GUILayout.Height(32)))
            {
                isInspectingDashboard = false;
                if (cockpitManager != null) cockpitManager.LookForward();
            }

            GUI.color = isInspectingDashboard ? Color.cyan : Color.white;
            if (GUILayout.Button("🎛️ Consola (I)", buttonSecondaryStyle, GUILayout.Width(140), GUILayout.Height(32)))
            {
                isInspectingDashboard = !isInspectingDashboard;
                if (cockpitManager != null)
                {
                    if (isInspectingDashboard) cockpitManager.LookAtDashboard();
                    else cockpitManager.LookForward();
                }
            }

            GUI.color = isAutopilotEnabled ? new Color(0.3f, 0.95f, 1f) : new Color(1f, 0.72f, 0.2f);
            string pilotBtnText = isAutopilotEnabled ? "🤖 Piloto: AUTOMÁTICO (P)" : "🕹️ Piloto: MANUAL (P)";
            if (GUILayout.Button(pilotBtnText, buttonPrimaryStyle, GUILayout.Width(215), GUILayout.Height(32)))
            {
                isAutopilotEnabled = !isAutopilotEnabled;
            }
            GUI.color = Color.white;

            if (selectedPropulsion == PropulsionMode.WarpDrive)
            {
                if (GUILayout.Button("⚡ Armonizar Casimir", buttonSecondaryStyle, GUILayout.Width(185), GUILayout.Height(32)))
                {
                    survivalSystem.warpBubbleStabilityPct = 100f;
                    survivalSystem.activeAlertMessage = "⚡ Frecuencia Casimir armonizada al 100%.";
                }
            }
            else
            {
                if (GUILayout.Button("💨 Purgar / Refrigerar", buttonSecondaryStyle, GUILayout.Width(185), GUILayout.Height(32)))
                {
                    survivalSystem.PurgeCryoValves();
                }
            }

            string ismText = survivalSystem.isISMDeflectorActive ? "🛡️ Escudo ISM: [ON]" : "🛡️ Escudo ISM: [OFF]";
            GUI.color = survivalSystem.isISMDeflectorActive ? Color.cyan : Color.white;
            if (GUILayout.Button(ismText, buttonSecondaryStyle, GUILayout.Width(168), GUILayout.Height(32)))
            {
                survivalSystem.ToggleISMDeflector();
            }
            GUI.color = Color.white;

            if (GUILayout.Button("🗺️ Mapa Táctico 2D (V)", buttonPrimaryStyle, GUILayout.Width(175), GUILayout.Height(32)))
            {
                TogglePerspective();
            }

            GUI.color = showSubsystemControls ? Color.cyan : new Color(0.95f, 0.85f, 0.4f);
            if (GUILayout.Button("⚙️ Variables / O₂", buttonSecondaryStyle, GUILayout.Width(160), GUILayout.Height(32)))
            {
                showSubsystemControls = !showSubsystemControls;
            }
            GUI.color = Color.white;

            GUILayout.FlexibleSpace();
            string hintText = isDisembarked
                ? "🖱️ <i>Clic en nave o F: Subir | Clic suelo: Caminar | T/G: EVA</i>"
                : (isMoving
                    ? "🖱️ <i>Clic: Ir a punto | Arrastre/Q/E: Girar | WASD: Caminar | M: Sentarse</i>"
                    : (!isAutopilotEnabled
                        ? "🕹️ <i>Manual: Q/E/Flechas = Virar | Shift/Ctrl = Empuje (-100% Retro a +180%) | 0% = Inercia Vacío</i>"
                        : "🖱️ <i>Clic suelo/puerta: Ir | Arrastre: Mirar | P: Control Manual</i>"));
            GUILayout.Label(hintText, smallStyle);
            GUILayout.EndHorizontal();

            // FILA 3 (solo en Piloto Manual): Mandos de timón directo, retroempuje/inercia/sobreempuje (-100%..+180%) y estado físico
            if (!isAutopilotEnabled)
            {
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>🕹️ TIMÓN MANUAL:</b>", smallStyle, GUILayout.Width(130), GUILayout.Height(30));

                if (GUILayout.Button("◀ -5°", buttonSecondaryStyle, GUILayout.Width(72), GUILayout.Height(30))) ApplyManualSteer(-5f, 0f);
                if (GUILayout.Button("▶ +5°", buttonSecondaryStyle, GUILayout.Width(72), GUILayout.Height(30))) ApplyManualSteer(5f, 0f);
                if (GUILayout.Button("▲ +4°", buttonSecondaryStyle, GUILayout.Width(72), GUILayout.Height(30))) ApplyManualSteer(0f, 4f);
                if (GUILayout.Button("▼ -4°", buttonSecondaryStyle, GUILayout.Width(72), GUILayout.Height(30))) ApplyManualSteer(0f, -4f);

                GUILayout.Space(8);
                if (GUILayout.Button("⏪ Retro -20%", buttonSecondaryStyle, GUILayout.Width(105), GUILayout.Height(30)))
                    manualThrottlePct = Mathf.Clamp(manualThrottlePct - 20f, -100f, 180f);

                if (GUILayout.Button("0% Inercia", buttonSecondaryStyle, GUILayout.Width(86), GUILayout.Height(30)))
                    manualThrottlePct = 0f;

                GUI.color = manualThrottlePct > 105f ? new Color(1f, 0.45f, 0.25f) : (manualThrottlePct < 0f ? new Color(0.95f, 0.78f, 0.25f) : Color.cyan);
                GUILayout.Label($"<b>Empuje: {manualThrottlePct:+0;-0;0}%</b>", smallStyle, GUILayout.Width(108), GUILayout.Height(30));
                GUI.color = Color.white;

                if (GUILayout.Button("🔥 +20%", buttonSecondaryStyle, GUILayout.Width(82), GUILayout.Height(30)))
                    manualThrottlePct = Mathf.Clamp(manualThrottlePct + 20f, -100f, 180f);

                GUILayout.Space(6);
                if (GUILayout.Button("🤖 Corregir Auto", buttonPrimaryStyle, GUILayout.Width(135), GUILayout.Height(30)))
                    isAutopilotEnabled = true;

                GUILayout.FlexibleSpace();
                bool isLandingSeq = (targetBody != null && targetBody.canLandOnSurface && selectedPropulsion == PropulsionMode.Chemical && flightProgress >= 0.86f);
                bool highRisk = Mathf.Abs(courseDeviationDeg) > 14f || Mathf.Abs(pitchDeviationDeg) > 14f || manualThrottlePct > 105f || (isLandingSeq && descentVelocityMs > 25.0);
                GUI.color = highRisk ? new Color(1f, 0.65f, 0.2f) : Color.white;
                string coastInfo = isInertialCoast ? " [INERCIA]" : "";
                string riskStr = isLandingSeq
                    ? $"<b>Desc: {landingAltitudeKm:N1} km | {descentVelocityMs:F1} m/s | g={currentLocalGravityMs2:F2}</b>"
                    : $"<b>v={currentVelocityKms:N1} km/s{coastInfo} | g={currentLocalGravityMs2:F2} | Desvío: {courseDeviationDeg:+0;-0;0}°</b>";
                GUILayout.Label(riskStr, smallStyle);
                GUI.color = Color.white;
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();

            // Botón flotante SIEMPRE visible en exterior (sólo si el banner de llegada no está ya mostrando su propio botón)
            if (isDisembarked && !survivalSystem.isMissionFailed && !isMissionSuccessModalOpen)
            {
                float boardY = 154f;
                float boardW = 540f;
                float boardX = (1920f - boardW) * 0.5f;
                GUI.Box(new Rect(boardX, boardY, boardW, 48f), "", panelBoxStyle);
                GUI.color = new Color(0.25f, 1f, 0.62f);
                if (GUI.Button(new Rect(boardX + 10f, boardY + 6f, boardW - 20f, 36f), "🚀 VOLVER / SUBIR A LA NAVE (F)  [o clic directo sobre el casco]", buttonPrimaryStyle))
                {
                    if (cockpitManager != null) cockpitManager.BoardShip(false);
                }
                GUI.color = Color.white;
            }

            // Panel interactivo de Variables Físicas & Soporte Vital (O₂, Presión, Empuje, Refrigeración, Escudo, Mezcla)
            if (showSubsystemControls)
            {
                DrawSubsystemControlsDrawer(dockY);
            }
        }

        private void DrawSubsystemControlsDrawer(float dockY)
        {
            float w = 590f;
            float h = 335f;
            float x = 1240f;
            float y = dockY - h - 10f;
            GUI.Box(new Rect(x, y, w, h), "", panelBoxStyle);
            GUI.DrawTexture(new Rect(x, y, w, 4f), texBarCyan);
            GUILayout.BeginArea(new Rect(x + 14f, y + 10f, w - 28f, h - 18f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>⚙️ VARIABLES FÍSICAS DE CABINA Y REACTOR</b>", headerStyle);
            if (GUILayout.Button("↺ Nominal", buttonSecondaryStyle, GUILayout.Width(95), GUILayout.Height(26)))
            {
                cabinPressureKpa = 101.3f;
                oxygenPercent = 21.0f;
                coolingPowerPct = 100f;
                shieldPowerPct = 100f;
                reactorMixturePct = 100f;
                manualThrottlePct = 100f;
            }
            if (GUILayout.Button("✖", buttonSecondaryStyle, GUILayout.Width(32), GUILayout.Height(26)))
            {
                showSubsystemControls = false;
            }
            GUILayout.EndHorizontal();

            float pO2 = cabinPressureKpa * (oxygenPercent / 100f);
            string pO2Color = pO2 < 12f ? "red" : (pO2 < 16f ? "yellow" : "lime");
            GUILayout.Label($"<b>Presión Parcial de Oxígeno (pO₂):</b> <color={pO2Color}>{pO2:F1} kPa</color>  |  <b>Estrés Térmico:</b> {(survivalSystem.engineThermalStressPct > 80f ? "<color=red>" : "<color=cyan>")}{survivalSystem.engineThermalStressPct:F1}%</color>", smallStyle);
            GUILayout.Space(6);

            DrawVariableRow("Presión Cabina", $"{cabinPressureKpa:F1} kPa", ref cabinPressureKpa, -10f, 10f, 30f, 150f);
            DrawVariableRow("Concentración O₂", $"{oxygenPercent:F1} %", ref oxygenPercent, -3f, 3f, 12f, 40f);
            DrawVariableRow("Refrigeración", $"{coolingPowerPct:F0} %", ref coolingPowerPct, -15f, 15f, 20f, 150f);
            DrawVariableRow("Potencia Escudo", $"{shieldPowerPct:F0} %", ref shieldPowerPct, -15f, 15f, 0f, 150f);
            DrawVariableRow("Mezcla Reactor", $"{reactorMixturePct:F0} %", ref reactorMixturePct, -10f, 10f, 70f, 130f);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Empuje (-100..+180):</b> <color={(manualThrottlePct > 105f ? "orange" : "cyan")}>{manualThrottlePct:+0;-0;0}%</color>", smallStyle, GUILayout.Width(215), GUILayout.Height(26));
            if (GUILayout.Button("− 20%", buttonSecondaryStyle, GUILayout.Width(65), GUILayout.Height(26)))
            {
                isAutopilotEnabled = false;
                manualThrottlePct = Mathf.Clamp(manualThrottlePct - 20f, -100f, 180f);
            }
            float newThr = GUILayout.HorizontalSlider(manualThrottlePct, -100f, 180f, GUILayout.Width(175));
            if (Mathf.Abs(newThr - manualThrottlePct) > 0.5f)
            {
                isAutopilotEnabled = false;
                manualThrottlePct = newThr;
            }
            if (GUILayout.Button("+ 20%", buttonSecondaryStyle, GUILayout.Width(65), GUILayout.Height(26)))
            {
                isAutopilotEnabled = false;
                manualThrottlePct = Mathf.Clamp(manualThrottlePct + 20f, -100f, 180f);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("<i><color=#AABBCC>Riesgos reales: pO₂ &lt; 9.5 kPa (Hipoxia letal), O₂ &gt; 30% + calor (Incendio), Empuje &gt; 105% o Refrig. baja (Explosión térmica / Agotar propelente).</color></i>", smallStyle);
            GUILayout.EndArea();
        }

        private void DrawVariableRow(string label, string valText, ref float val, float stepDown, float stepUp, float minVal, float maxVal)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>{label}:</b> <color=cyan>{valText}</color>", smallStyle, GUILayout.Width(215), GUILayout.Height(26));
            if (GUILayout.Button("−", buttonSecondaryStyle, GUILayout.Width(65), GUILayout.Height(26)))
            {
                val = Mathf.Clamp(val + stepDown, minVal, maxVal);
            }
            val = GUILayout.HorizontalSlider(val, minVal, maxVal, GUILayout.Width(175));
            if (GUILayout.Button("+", buttonSecondaryStyle, GUILayout.Width(65), GUILayout.Height(26)))
            {
                val = Mathf.Clamp(val + stepUp, minVal, maxVal);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        private void DrawFloatingExtraTelemetryCards()
        {
            // Tarjeta Superior: Telemetría de Vuelo y Astrodinámica
            Rect cardRect = new Rect(1410, 60, 485, 420);
            GUI.Box(cardRect, "", telemetryCardStyle);
            GUILayout.BeginArea(new Rect(1425, 70, 455, 400));

            GUILayout.Label($"<b>📊 TELEMETRÍA EN CABINA POV</b>", headerStyle);
            GUILayout.Space(6);
            GUILayout.Label($"• <b>Destino:</b> <color=cyan>{targetBody?.bodyName}</color> ({SpaceConstants.FormatDistance(currentRemainingDistanceKm)} rest.)", bodyStyle);
            GUILayout.Label($"• <b>Fuerza G Sentida:</b> {currentGForce:F2} g ({((currentGForce == 0) ? "Inercial Cero-G Puro" : "Aceleración")})", bodyStyle);
            GUILayout.Label($"• <b>Velocidad:</b> {currentVelocityKms:N0} km/s", bodyStyle);

            if (targetBody != null)
            {
                FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm);
                GUILayout.Label($"• <b>Velocidad %c:</b> {(calc.velocityFractionC >= 1.0 ? $"{calc.velocityFractionC:F1}c" : $"{(calc.velocityFractionC * 100f):F2}% c")}", bodyStyle);
                GUILayout.Label($"• <b>Tiempo Tierra:</b> {SpaceConstants.FormatTime(flightElapsedTimeEarth)}", bodyStyle);
                GUILayout.Label($"• <b>Tiempo Tripulación (tau):</b> {SpaceConstants.FormatTime(flightElapsedTimeShip)}", bodyStyle);

                GUILayout.Space(6);
                if (selectedPropulsion == PropulsionMode.WarpDrive)
                    GUILayout.Label("<b>Reserva del Reactor Cuántico Casimir (ρ < 0):</b>", bodyStyle);
                else
                    GUILayout.Label("<b>Consumo de Masa de Reacción (Propelente):</b>", bodyStyle);

                float fuelFraction = (calc.fuelMassKg > 0.0) ? Mathf.Clamp01((float)(currentRemainingFuelKg / calc.fuelMassKg)) : 1.0f;

                Rect barBg = GUILayoutUtility.GetRect(440, 18);
                GUI.DrawTexture(barBg, texPanelAccent);
                Rect barFill = new Rect(barBg.x, barBg.y, barBg.width * fuelFraction, barBg.height);
                GUI.DrawTexture(barFill, (fuelFraction < 0.15f) ? texBarRed : (selectedPropulsion == PropulsionMode.WarpDrive ? texBarCyan : texBarGreen));

                if (selectedPropulsion == PropulsionMode.WarpDrive)
                    GUILayout.Label($"Energía Exótica Disponible: {calc.exoticEnergyJoules:E2} J [Sin masa de reacción]", smallStyle);
                else
                    GUILayout.Label($"Combustible Restante: {currentRemainingFuelKg:N0} kg ({(fuelFraction * 100f):F1}%)", smallStyle);
            }

            GUILayout.EndArea();

            // Tarjeta Inferior: Supervivencia, Salud y Ensamblaje del Vehículo
            Rect survCardRect = new Rect(1410, 492, 485, 516);
            GUI.Box(survCardRect, "", telemetryCardStyle);
            GUILayout.BeginArea(new Rect(1425, 502, 455, 496));

            GUILayout.Label("<b>🛡️ SUPERVIVENCIA & ENSAMBLAJE</b>", headerStyle);
            GUILayout.Space(4);

            MaterialProperties matProps = ShipConfiguration.GetProperties(shipConfig.materialTier);
            GUILayout.Label($"• <b>Chasis:</b> <color=cyan>{matProps.name}</color>", bodyStyle);
            GUILayout.Label($"• <b>Blindaje:</b> {shipConfig.GetShieldThicknessCm()} cm (+{shipConfig.CalculateShieldMassKg():N0} kg)", bodyStyle);
            GUILayout.Label($"• <b>Perfil:</b> {((shipConfig.routeProfile == RouteProfile.SafeShieldedCorridor) ? "🛡️ Corredor Seguro" : "⚡ Ruta Directa")}", bodyStyle);

            GUILayout.Space(6);
            // 1. Integridad del Casco
            GUILayout.Label($"<b>Integridad Estructural del Casco:</b> {survivalSystem.hullIntegrityPct:F1}%", bodyStyle);
            Rect hullBg = GUILayoutUtility.GetRect(440, 16);
            GUI.DrawTexture(hullBg, texPanelAccent);
            float hullW = hullBg.width * Mathf.Clamp01(survivalSystem.hullIntegrityPct / 100f);
            Texture2D hullBarColor = (survivalSystem.hullIntegrityPct > 70f) ? texBarGreen : (survivalSystem.hullIntegrityPct > 35f ? texBarYellow : texBarRed);
            GUI.DrawTexture(new Rect(hullBg.x, hullBg.y, hullW, hullBg.height), hullBarColor);

            GUILayout.Space(6);
            // 2. Dosis de Radiación Acumulada
            GUILayout.Label($"<b>Dosis de Radiación:</b> {survivalSystem.accumulatedRadiation_mSv:F2} mSv / 3.500 mSv", bodyStyle);
            Rect radBg = GUILayoutUtility.GetRect(440, 16);
            GUI.DrawTexture(radBg, texPanelAccent);
            float radFraction = Mathf.Clamp01((float)(survivalSystem.accumulatedRadiation_mSv / 3500.0));
            Texture2D radBarColor = (radFraction < 0.28f) ? texBarGreen : (radFraction < 0.70f ? texBarYellow : texBarRed);
            GUI.DrawTexture(new Rect(radBg.x, radBg.y, radBg.width * radFraction, radBg.height), radBarColor);
            GUILayout.Label("<size=11><i>< 250 mSv: Seguro | > 1.000 mSv: Daño Celular | 3.500 mSv: Letal</i></size>", smallStyle);

            GUILayout.Space(6);
            if (selectedPropulsion == PropulsionMode.WarpDrive)
            {
                // Integridad Geométrica Burbuja Casimir
                GUILayout.Label($"<b>Integridad Geométrica de la Burbuja:</b> {survivalSystem.warpBubbleStabilityPct:F1}%", bodyStyle);
                Rect warpBg = GUILayoutUtility.GetRect(440, 16);
                GUI.DrawTexture(warpBg, texPanelAccent);
                float warpW = warpBg.width * Mathf.Clamp01(survivalSystem.warpBubbleStabilityPct / 100f);
                GUI.DrawTexture(new Rect(warpBg.x, warpBg.y, warpW, warpBg.height), (survivalSystem.warpBubbleStabilityPct > 50f) ? texBarCyan : texBarRed);
                GUILayout.Label("<size=11><i>Geometría métrica f(rs) | Sin deformación por marea ni colisión ISM</i></size>", smallStyle);
            }
            else
            {
                // Estrés Térmico del Reactor
                GUILayout.Label($"<b>Estrés Térmico de Propulsión:</b> {survivalSystem.engineThermalStressPct:F1}%", bodyStyle);
                Rect thermBg = GUILayoutUtility.GetRect(440, 16);
                GUI.DrawTexture(thermBg, texPanelAccent);
                float thermW = thermBg.width * Mathf.Clamp01(survivalSystem.engineThermalStressPct / 100f);
                Texture2D thermBarColor = (survivalSystem.engineThermalStressPct < 50f) ? texBarGreen : (survivalSystem.engineThermalStressPct < 75f ? texBarYellow : texBarRed);
                GUI.DrawTexture(new Rect(thermBg.x, thermBg.y, thermW, thermBg.height), thermBarColor);
            }

            GUILayout.Space(6);
            string fuelNote = (shipConfig.fuelLoadingPercentage > 180f) ? "<color=red>Sobrepresión Peligrosa</color>" : 
                              ((shipConfig.fuelLoadingPercentage > 130f) ? "<color=yellow>Sobrecarga</color>" : 
                              ((shipConfig.fuelLoadingPercentage < 95f) ? "<color=orange>Déficit de Retorno</color>" : "<color=green>Nominal (+15% Margen)</color>"));
            string fuelParamName = (selectedPropulsion == PropulsionMode.WarpDrive) ? "Banco Cuántico Cargado" : "Carga Combustible";
            GUILayout.Label($"• <b>{fuelParamName}:</b> {shipConfig.fuelLoadingPercentage:F0}% ({fuelNote})", bodyStyle);

            GUILayout.EndArea();
        }

        /// <summary>
        /// Renderizado contextual en el modo Mapa Táctico 2D.
        /// </summary>
        private void DrawTacticalMap2DUI()
        {
            // MODO MAPA TÁCTICO 2D: Etiquetas interactivas sobre planetas y zonas de peligro
            DrawInteractiveBodyLabels();

            // Selector de 3 Escalas Espaciales (Sistema Local Tierra-Luna / Sistema Solar / Escala Interestelar)
            GUI.Box(new Rect(420, 152, 1080, 38), "", panelBoxStyle);
            GUILayout.BeginArea(new Rect(432, 156, 1056, 30));
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>🔭 ESCALA DEL MAPA 2D:</b>", smallStyle, GUILayout.Width(175), GUILayout.Height(28));
            if (GUILayout.Button("🌍 Sistema Local (Tierra–Luna)", buttonSecondaryStyle, GUILayout.Width(245), GUILayout.Height(28)))
            {
                if (spaceCamera != null && earthBody != null)
                    spaceCamera.SetMode(CameraFollowMode.FocusEarth, earthBody.transform, 5.2f);
            }
            if (GUILayout.Button("☀️ Sistema Solar (Órbitas Elípticas)", buttonSecondaryStyle, GUILayout.Width(265), GUILayout.Height(28)))
            {
                if (spaceCamera != null && sunBody != null)
                    spaceCamera.SetMode(CameraFollowMode.FocusSun, sunBody.transform, 56f);
                else if (spaceCamera != null)
                    spaceCamera.CenterOnPosition(new Vector3(-14f, 0f, 0f), 56f);
            }
            if (GUILayout.Button("🌌 Escala Interestelar & Galáctica", buttonSecondaryStyle, GUILayout.Width(255), GUILayout.Height(28)))
            {
                if (spaceCamera != null)
                    spaceCamera.CenterOnPosition(new Vector3(135f, 0f, 0f), 148f);
            }
            if (GUILayout.Button("🚀 Nave", buttonPrimaryStyle, GUILayout.Width(90), GUILayout.Height(28)))
            {
                if (spaceCamera != null && spaceshipObj != null)
                    spaceCamera.SetMode(CameraFollowMode.FollowShip, spaceshipObj.transform, 14f);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Badge central superior de Perfil de Ruta
            GUI.Box(new Rect(420, 194, 1080, 34), "", telemetryCardStyle);
            string profileDesc = shipConfig.routeProfile switch
            {
                RouteProfile.CustomManualWaypoint => "<b>✏️ PERFIL ACTIVO: Waypoints Manuales Bezier (Control Interactivo de Esquiva)</b>",
                RouteProfile.SafeShieldedCorridor => "<b>🛡️ PERFIL ACTIVO: Corredor Seguro (Trayectoria Curva Anti-Radiación)</b>",
                RouteProfile.HohmannElliptic => "<b>🔄 PERFIL ACTIVO: Transferencia Hohmann (Mínima Energía Inercial)</b>",
                RouteProfile.GravityAssistSlingshot => "<b>🪐 PERFIL ACTIVO: Asistencia Gravitatoria (Impulso Planetario)</b>",
                _ => "<b>⚡ PERFIL ACTIVO: Ruta Directa (Trayectoria Rectilínea de Máximo Empuje)</b>"
            };
            GUI.Label(new Rect(435, 199, 1050, 24), profileDesc, bodyStyle);

            // Panel de Control Interactivo de Navegación Manual Bezier
            if (shipConfig.routeProfile == RouteProfile.CustomManualWaypoint)
            {
                Rect manualHudRect = new Rect(420, 232, 1080, 85);
                GUI.Box(manualHudRect, "", panelBoxStyle);
                GUILayout.BeginArea(new Rect(435, 236, 1050, 78));
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>📍 TRAZADO BEZIER (ESQUIVAR RADIACIÓN / POLVO ISM):</b>", headerStyle, GUILayout.Width(440));
                if (GUILayout.Button("🛡️ Evadir Sol (+16.0)", buttonSecondaryStyle, GUILayout.Width(170), GUILayout.Height(24)))
                {
                    shipConfig.manualArcHeight = 16.0f;
                    shipConfig.manualInflectionT = 0.45f;
                }
                if (GUILayout.Button("🪐 Slingshot (-12.0)", buttonSecondaryStyle, GUILayout.Width(160), GUILayout.Height(24)))
                {
                    shipConfig.manualArcHeight = -12.0f;
                    shipConfig.manualInflectionT = 0.35f;
                }
                if (GUILayout.Button("🛡️ Desvío (+8.0)", buttonSecondaryStyle, GUILayout.Width(140), GUILayout.Height(24)))
                {
                    shipConfig.manualArcHeight = 8.0f;
                    shipConfig.manualInflectionT = 0.50f;
                }
                if (GUILayout.Button("⚡ Recta (0.0)", buttonSecondaryStyle, GUILayout.Width(120), GUILayout.Height(24)))
                {
                    shipConfig.manualArcHeight = 0.0f;
                    shipConfig.manualInflectionT = 0.50f;
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(2);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Curvatura Arco: <b>{shipConfig.manualArcHeight:F1} UA</b>", smallStyle, GUILayout.Width(140));
                shipConfig.manualArcHeight = GUILayout.HorizontalSlider(shipConfig.manualArcHeight, -25f, 25f, GUILayout.Width(350));
                GUILayout.Space(25);
                GUILayout.Label($"Punto Inflexión: <b>{shipConfig.manualInflectionT:F2}</b>", smallStyle, GUILayout.Width(140));
                shipConfig.manualInflectionT = GUILayout.HorizontalSlider(shipConfig.manualInflectionT, 0.05f, 0.95f, GUILayout.Width(330));
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }

            // Panel Izquierdo: Selección y Despacho de Vuelo
            Rect leftRect = new Rect(25, 155, 380, 830);
            GUI.Box(leftRect, "", panelBoxStyle);
            GUILayout.BeginArea(new Rect(40, 168, 350, 800));

            GUILayout.Label("<b>🎯 SELECCIÓN DE DESTINO:</b>", headerStyle);
            destScrollPos = GUILayout.BeginScrollView(destScrollPos, GUILayout.Height(240));
            for (int i = 0; i < celestialBodies.Count; i++)
            {
                var body = celestialBodies[i];
                bool isSelected = (i == selectedDestinationIndex);
                string mark = isSelected ? "▶ " : "  ";
                GUI.color = isSelected ? Color.cyan : Color.white;
                if (GUILayout.Button($"{mark}{body.bodyName}", GUILayout.Height(24)))
                {
                    SetDestination(i);
                }
                GUI.color = Color.white;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(10);
            GUILayout.Label("<b>⚡ Modo de Propulsión:</b>", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(selectedPropulsion == PropulsionMode.Chemical, "Química", buttonSecondaryStyle, GUILayout.Height(32)))
            {
                if (selectedPropulsion != PropulsionMode.Chemical) { selectedPropulsion = PropulsionMode.Chemical; if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion); }
            }
            if (GUILayout.Toggle(selectedPropulsion == PropulsionMode.Antimatter, "Antimateria", buttonSecondaryStyle, GUILayout.Height(32)))
            {
                if (selectedPropulsion != PropulsionMode.Antimatter) { selectedPropulsion = PropulsionMode.Antimatter; if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion); }
            }
            if (GUILayout.Toggle(selectedPropulsion == PropulsionMode.WarpDrive, "Warp", buttonSecondaryStyle, GUILayout.Height(32)))
            {
                if (selectedPropulsion != PropulsionMode.WarpDrive) { selectedPropulsion = PropulsionMode.WarpDrive; if (cockpitManager != null) cockpitManager.SetCockpitMode(selectedPropulsion); }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14);
            GUI.color = isFlying ? Color.yellow : Color.green;
            if (GUILayout.Button(isFlying ? "🚀 EN VUELO..." : "▶ INICIAR VUELO", buttonPrimaryStyle, GUILayout.Height(44)))
            {
                if (!isFlying) StartFlight();
            }
            GUI.color = Color.white;

            GUILayout.Space(8);
            if (GUILayout.Button("↺ Regresar a Órbita Terrestre (R)", buttonSecondaryStyle, GUILayout.Height(32)))
            {
                ResetToEarth();
            }

            GUILayout.Space(14);
            GUILayout.Label("<b>🌐 Cuadrícula y Anillos UA:</b>", bodyStyle);
            if (astroGrid != null)
            {
                float newOp = GUILayout.HorizontalSlider(astroGrid.gridOpacity, 0.02f, 0.45f);
                if (Mathf.Abs(newOp - astroGrid.gridOpacity) > 0.005f) astroGrid.SetOpacity(newOp);
                GUILayout.Label($"Opacidad: {(astroGrid.gridOpacity * 100f):F0}%", smallStyle);
            }

            GUILayout.EndArea();

            // Panel Derecho: Telemetría Científica y Relativista
            Rect rightRect = new Rect(1515, 155, 380, 830);
            GUI.Box(rightRect, "", panelBoxStyle);
            GUILayout.BeginArea(new Rect(1530, 168, 350, 800));

            GUILayout.Label("<b>📊 TELEMETRÍA Y FÍSICA RELATIVISTA</b>", headerStyle);
            GUILayout.Space(8);

            if (targetBody != null)
            {
                FlightCalculation calc = PropulsionPhysics.CalculateTrip(selectedPropulsion, targetBody.distanceFromEarthKm);

                GUILayout.Label($"<b>Destino:</b> <color=cyan>{targetBody.bodyName}</color>", bodyStyle);
                GUILayout.Label($"<b>Distancia:</b> {SpaceConstants.FormatDistance(targetBody.distanceFromEarthKm)}", bodyStyle);
                GUILayout.Label($"<b>Principio:</b> {calc.modeName}", bodyStyle);
                GUILayout.Space(6);

                GUILayout.Box($"<b>ESTADO DEL VUELO:</b> {flightStatus}\n" +
                              $"<b>Progreso:</b> {(flightProgress * 100f):F1}%\n" +
                              $"<b>Recorrido:</b> {SpaceConstants.FormatDistance(currentDistanceCoveredKm)}\n" +
                              $"<b>Restante:</b> {SpaceConstants.FormatDistance(currentRemainingDistanceKm)}", presetCardStyle, GUILayout.Height(90));

                GUILayout.Space(8);
                GUILayout.Label($"• <b>Tiempo Tierra:</b> {SpaceConstants.FormatTime(flightElapsedTimeEarth)} / {SpaceConstants.FormatTime(calc.travelTimeEarthSeconds)}", bodyStyle);
                GUILayout.Label($"• <b>Tiempo Tripulación (tau):</b> {SpaceConstants.FormatTime(flightElapsedTimeShip)} / {SpaceConstants.FormatTime(calc.travelTimeShipSeconds)}", bodyStyle);
                GUILayout.Label($"• <b>Velocidad Máxima:</b> {calc.maxVelocityKms:N0} km/s ({(calc.velocityFractionC >= 1.0 ? $"{calc.velocityFractionC:F1}c" : $"{(calc.velocityFractionC * 100f):F2}% c")})", bodyStyle);
                GUILayout.Label($"• <b>Factor Lorentz gamma:</b> {calc.lorentzGamma:F4}", bodyStyle);
                GUILayout.Label($"• <b>Fuerzas G Sentidas:</b> {calc.feltGForce:F2} g", bodyStyle);

                if (selectedPropulsion == PropulsionMode.WarpDrive)
                {
                    GUILayout.Label($"• <b>Energía Exótica:</b> {calc.exoticEnergyJoules:E2} J", bodyStyle);
                    GUILayout.Label($"• <b>Masa de Reacción:</b> 0.0 kg (Espacio en compresión)", bodyStyle);
                }
                else if (selectedPropulsion == PropulsionMode.Antimatter)
                {
                    GUILayout.Label($"• <b>Antimateria:</b> {calc.antimatterMassKg:N1} kg", bodyStyle);
                    GUILayout.Label($"• <b>Combustible Restante:</b> {currentRemainingFuelKg:N1} kg", bodyStyle);
                }
                else
                {
                    GUILayout.Label($"• <b>Combustible Requerido:</b> {calc.fuelMassKg:N1} kg", bodyStyle);
                    GUILayout.Label($"• <b>Combustible Restante:</b> {currentRemainingFuelKg:N1} kg", bodyStyle);
                }

                GUILayout.Space(8);
                GUILayout.Label($"<b>Efecto Temporal:</b>\n<size=12>{calc.timeDilationSummary}</size>", smallStyle);
            }

            GUILayout.EndArea();

            // Panel Inferior: Controles de Cámara 2D
            Rect botRect = new Rect(25, 1000, 1870, 65);
            GUI.Box(botRect, "", panelBoxStyle);
            GUILayout.BeginArea(new Rect(40, 1012, 1840, 45));
            GUILayout.BeginHorizontal();

            GUILayout.Label("<b>🔭 Controles de Cámara 2D:</b>", headerStyle, GUILayout.Width(240));

            if (GUILayout.Button("Cámara Libre", buttonSecondaryStyle, GUILayout.Width(110), GUILayout.Height(30)))
            {
                if (spaceCamera != null) spaceCamera.SetMode(CameraFollowMode.Free);
            }
            if (GUILayout.Button("Fijar Nave", buttonSecondaryStyle, GUILayout.Width(100), GUILayout.Height(30)))
            {
                if (spaceCamera != null && spaceshipObj != null) spaceCamera.SetMode(CameraFollowMode.FollowShip, spaceshipObj.transform, 6.0f);
            }
            if (GUILayout.Button("Fijar Tierra", buttonSecondaryStyle, GUILayout.Width(100), GUILayout.Height(30)))
            {
                if (spaceCamera != null && earthBody != null) spaceCamera.SetMode(CameraFollowMode.FocusEarth, earthBody.transform, 6.0f);
            }
            if (GUILayout.Button("Fijar Destino", buttonSecondaryStyle, GUILayout.Width(110), GUILayout.Height(30)))
            {
                if (spaceCamera != null && targetBody != null) spaceCamera.SetMode(CameraFollowMode.FocusTarget, targetBody.transform, 8.0f);
            }

            GUILayout.Space(12);
            if (GUILayout.Button("🔍 +", buttonSecondaryStyle, GUILayout.Width(50), GUILayout.Height(30)))
            {
                if (spaceCamera != null) spaceCamera.ZoomIn();
            }
            if (GUILayout.Button("🔍 -", buttonSecondaryStyle, GUILayout.Width(50), GUILayout.Height(30)))
            {
                if (spaceCamera != null) spaceCamera.ZoomOut();
            }

            if (GUILayout.Button("Vista Solar", buttonSecondaryStyle, GUILayout.Width(110), GUILayout.Height(30)))
            {
                if (spaceCamera != null) spaceCamera.CenterOnPosition(new Vector3(0f, 0f, -10f), 32.0f);
            }
            if (GUILayout.Button("Oort / Interestelar", buttonSecondaryStyle, GUILayout.Width(150), GUILayout.Height(30)))
            {
                if (spaceCamera != null) spaceCamera.CenterOnPosition(new Vector3(140f, 0f, -10f), 85.0f);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("🖱️ <b>Rueda:</b> Zoom | <b>Arrastrar Clic:</b> Paneo | <b>WASD:</b> Mover espacio | <b>V:</b> Volver a Cabina", bodyStyle);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>
        /// Menú de pausa modal centrado.
        /// </summary>
        private void DrawPauseMenu()
        {
            GUI.DrawTexture(new Rect(0, 0, 1920, 1080), texVignette);

            float modalW = 720f;
            float modalH = 500f;
            float modalX = (1920f - modalW) * 0.5f;
            float modalY = (1080f - modalH) * 0.5f;

            GUI.Box(new Rect(modalX, modalY, modalW, modalH), "", panelBoxStyle);

            GUILayout.BeginArea(new Rect(modalX + 35, modalY + 28, modalW - 70, modalH - 56));
            GUILayout.Label("⏸ SIMULACIÓN EN PAUSA", titleStyle);
            GUILayout.Space(6);
            GUILayout.Label($"Trayectoria actual: {originBodyName} ➔ <color=cyan>{targetBody?.bodyName}</color>", subtitleStyle);
            GUILayout.Space(14);

            GUILayout.Box($"<b>Progreso del Vuelo:</b> {(flightProgress * 100f):F1}%\n" +
                          $"<b>Distancia Recorrida:</b> {SpaceConstants.FormatDistance(currentDistanceCoveredKm)}\n" +
                          $"<b>Distancia Restante:</b> {SpaceConstants.FormatDistance(currentRemainingDistanceKm)}\n" +
                          $"<b>Tiempo Transcurrido (Tierra):</b> {SpaceConstants.FormatTime(flightElapsedTimeEarth)}\n" +
                          $"<b>Modo Activo:</b> {selectedPropulsion}", presetCardStyle, GUILayout.Height(105));

            GUILayout.Space(16);

            GUI.color = new Color(0.2f, 1f, 0.6f);
            if (GUILayout.Button("▶ REANUDAR VUELO (Espacio)", buttonPrimaryStyle, GUILayout.Height(46)))
            {
                currentUIState = SimulationUIState.InFlight;
                isPaused = false;
            }
            GUI.color = Color.white;
            GUILayout.Space(8);

            if (GUILayout.Button("↺ Reiniciar Vuelo a la Tierra (R)", buttonSecondaryStyle, GUILayout.Height(38)))
            {
                ResetToEarth();
                currentUIState = SimulationUIState.InFlight;
                isPaused = false;
            }
            GUILayout.Space(8);

            string toggleViewText = (currentPerspective == ViewPerspective.CockpitPOV3D)
                ? "🗺️ Cambiar a Mapa Táctico 2D (V)"
                : "💺 Entrar a Cabina 3D POV (V)";
            if (GUILayout.Button(toggleViewText, buttonSecondaryStyle, GUILayout.Height(38)))
            {
                TogglePerspective();
            }
            GUILayout.Space(8);

            GUI.color = new Color(1f, 0.75f, 0.4f);
            if (GUILayout.Button("🏠 Regresar al Menú Principal de Simulaciones", buttonSecondaryStyle, GUILayout.Height(38)))
            {
                currentUIState = SimulationUIState.MainMenu;
                isPaused = true;
            }
            GUI.color = Color.white;

            GUILayout.EndArea();
        }

        /// <summary>
        /// Animación y secuencia de alarma estroboscópica de 4 segundos previa a la autopsia técnica.
        /// </summary>
        private void DrawCatastropheAlarmSequence()
        {
            // Parpadeo estroboscópico de emergencia roja a pantalla completa
            float strobe = Mathf.Abs(Mathf.Sin(Time.time * 8.0f));
            GUI.color = new Color(1f, 0.05f, 0.05f, 0.35f * strobe);
            GUI.DrawTexture(new Rect(0, 0, 1920, 1080), texVignette);
            GUI.color = Color.white;

            // Alerta central palpitante de evacuación / destrucción del vehículo
            float boxW = 880f;
            float boxH = 210f;
            float boxX = (1920f - boxW) * 0.5f;
            float boxY = (1080f - boxH) * 0.5f - 60f;

            GUI.Box(new Rect(boxX, boxY, boxW, boxH), "", panelBoxStyle);
            GUI.DrawTexture(new Rect(boxX, boxY, boxW, 8), texAlertRed);

            GUILayout.BeginArea(new Rect(boxX + 30, boxY + 20, boxW - 60, boxH - 35));
            GUI.color = new Color(1f, 0.25f, 0.25f);
            GUILayout.Label("🚨 ¡ALARMA DE CATÁSTROFE / FALLO CRÍTICO EN PROCESO! 🚨", titleStyle);
            GUI.color = Color.white;
            GUILayout.Space(8);
            GUILayout.Label($"<b>Causa Inminente:</b> <color=red>{survivalSystem.catastropheType}</color>", headerStyle);
            GUILayout.Label($"<b>Colapso Estructural y Destrucción en:</b> <color=yellow>{survivalSystem.catastropheTimer:F1} segundos</color>", bodyStyle);
            GUILayout.Label("<i>¡Sacudida inercial violenta registrada en cabina! Registradores de vuelo grabando telemetría final...</i>", smallStyle);
            GUILayout.EndArea();
        }

        /// <summary>
        /// Modal de autopsia técnica y opciones de recuperación ante fallo catastrófico del vehículo.
        /// </summary>
        private void DrawMissionFailureModal()
        {
            GUI.DrawTexture(new Rect(0, 0, 1920, 1080), texVignette);

            float modalW = 820f;
            float modalH = 580f;
            float modalX = (1920f - modalW) * 0.5f;
            float modalY = (1080f - modalH) * 0.5f;

            GUI.Box(new Rect(modalX, modalY, modalW, modalH), "", panelBoxStyle);

            // Borde superior rojo de advertencia
            GUI.DrawTexture(new Rect(modalX, modalY, modalW, 6), texAlertRed);

            GUILayout.BeginArea(new Rect(modalX + 35, modalY + 22, modalW - 70, modalH - 44));

            GUI.color = new Color(1f, 0.25f, 0.25f);
            GUILayout.Label("💥 MISIÓN FALLIDA — CATASTROFE VEHICULAR", titleStyle);
            GUI.color = Color.white;
            GUILayout.Space(2);
            GUILayout.Label("La integridad de la nave o la vida de la tripulación han sido comprometidas.", subtitleStyle);
            GUILayout.Space(12);

            // Diagnóstico de Causa
            GUI.color = new Color(1f, 0.35f, 0.35f);
            GUILayout.Box($"<b>DICTAMEN DE FALLO:</b>\n<size=15>{survivalSystem.failureReason}</size>", presetCardStyle, GUILayout.Height(75));
            GUI.color = Color.white;

            GUILayout.Space(10);
            GUILayout.Label("<b>📊 Telemetría en el Momento del Colapso:</b>", headerStyle);
            MaterialProperties curProps = ShipConfiguration.GetProperties(shipConfig.materialTier);
            GUILayout.Box($"• <b>Misión:</b> {originBodyName} ➔ <color=cyan>{targetBody?.bodyName}</color> (Progreso alcanzado: {(flightProgress * 100f):F1}%)\n" +
                          $"• <b>Estructura / Chasis:</b> {curProps.name} | <b>Blindaje:</b> {shipConfig.GetShieldThicknessCm()} cm\n" +
                          $"• <b>Integridad del Casco:</b> <color=red>{survivalSystem.hullIntegrityPct:F1}%</color> | <b>Fuerza G:</b> {currentGForce:F2} g\n" +
                          $"• <b>Dosis de Radiación:</b> <color=orange>{survivalSystem.accumulatedRadiation_mSv:F2} mSv</color> (Límite biológico letal: 3.500 mSv)\n" +
                          $"• <b>Carga de Combustible Inicial:</b> {shipConfig.fuelLoadingPercentage:F0}% ({((shipConfig.fuelLoadingPercentage > 150f) ? "Sobrecarga Crítica" : "Estándar")})",
                          presetCardStyle, GUILayout.Height(130));

            GUILayout.Space(10);
            GUILayout.Label("<b>💡 Recomendación Técnica del Astillero:</b>", smallStyle);
            string tip = "Ajuste los materiales o la carga de propelente en el Taller de Ensamblaje.";
            if (shipConfig.fuelLoadingPercentage > 180f)
                tip = "Riesgo de sobrepresión criogénica o fuga magnética por exceso de propelente. Reduzca la carga a 100%-120%.";
            else if (survivalSystem.accumulatedRadiation_mSv >= 3500.0)
                tip = "Dosis letal de radiación cósmica. Equipe blindaje pesado (5-10 cm) o active el 'Corredor Seguro' para evitar cinturones radiactivos.";
            else if (shipConfig.materialTier == ShipMaterialTier.Tier1_Aerospace_AlLi && selectedPropulsion != PropulsionMode.Chemical)
                tip = "Incompatibilidad de material: La aleación Al-Li no resiste el bombardeo ISM relativista ni la curvatura Alcubierre. Actualice a Tier 2 o Tier 3.";
            GUILayout.Label($"<color=yellow><i>{tip}</i></color>", smallStyle);

            GUILayout.Space(16);
            GUILayout.BeginHorizontal();
            GUI.color = new Color(0.2f, 1f, 0.6f);
            if (GUILayout.Button("🔄 REINTENTAR MISIÓN", buttonPrimaryStyle, GUILayout.Height(46)))
            {
                ResetToEarth();
                StartFlight();
            }
            GUI.color = new Color(0.3f, 0.8f, 1f);
            if (GUILayout.Button("🛠️ IR AL TALLER DE ENSAMBLAJE", buttonSecondaryStyle, GUILayout.Height(46)))
            {
                ResetToEarth();
                currentUIState = SimulationUIState.MainMenu;
                mainMenuTab = 1;
            }
            GUI.color = new Color(1f, 0.8f, 0.4f);
            if (GUILayout.Button("🏠 MENÚ PRINCIPAL", buttonSecondaryStyle, GUILayout.Height(46)))
            {
                ResetToEarth();
                currentUIState = SimulationUIState.MainMenu;
                mainMenuTab = 0;
            }
            GUI.color = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        /// <summary>
        /// Modal interactivo de verificación previa al despegue (Pre-flight Checklist) para los 5 subsistemas de cada nave.
        /// </summary>
        private void DrawPreFlightChecklistModal()
        {
            GUI.DrawTexture(new Rect(0, 0, 1920, 1080), texVignette);

            float modalW = 1060f;
            float modalH = 720f;
            float modalX = (1920f - modalW) * 0.5f;
            float modalY = (1080f - modalH) * 0.5f;

            GUI.Box(new Rect(modalX, modalY, modalW, modalH), "", panelBoxStyle);

            GUILayout.BeginArea(new Rect(modalX + 35, modalY + 22, modalW - 70, modalH - 44));

            string propIcon = (selectedPropulsion == PropulsionMode.Chemical) ? "🚀" : (selectedPropulsion == PropulsionMode.Antimatter ? "⚛️" : "🌌");
            string propName = (selectedPropulsion == PropulsionMode.Chemical) ? "PROPULSIÓN QUÍMICA CRIOGÉNICA (LOX/LH2)" : (selectedPropulsion == PropulsionMode.Antimatter ? "REACTOR DE ANTIMATERIA RELATIVISTA (HAZ DE PIONES)" : "MOTOR DE CURVATURA WARP ALCUBIERRE (MÉTRICA CASIMIR)");

            GUILayout.Label("🛠️ PROTOCOLO DE COMPROBACIÓN PRE-VUELO (PRE-FLIGHT CHECKLIST)", titleStyle);
            GUILayout.Space(2);
            GUILayout.Label($"Nave: <b>{propIcon} {propName}</b> | Destino: <color=cyan>{targetBody?.bodyName}</color> | Distancia: {SpaceConstants.FormatDistance(targetBody?.distanceFromEarthKm ?? 0)}", subtitleStyle);
            GUILayout.Space(12);

            (string sysName, string sysDesc)[] checks = selectedPropulsion switch
            {
                PropulsionMode.Antimatter => new (string, string)[]
                {
                    ("1. Trampa Superconductora Penning (Campo 12.4 T / 4.2 K Helio)", "Bobinas Nb3Sn energizadas a 850 A. Criostato con helio superfluido a 4.2 K nominal."),
                    ("2. Vacío Ultra-Alto de Confinamiento (P < 1.2×10⁻¹² Torr)", "Cámara de reacción libre de materia bariónica espuria para evitar aniquilaciones descontroladas."),
                    ("3. Sincronizador de Inyección de Antiprotones (Haz 187 MeV)", "Haz colimado de antiprotones calibrado y sincronizado con deflector electrostático de flujo."),
                    ("4. Refrigeración Criogénica de Tobera Magnética de Piones", "Bobinas magnéticas superconductoras de 45 T refrigeradas para guiar el chorro de piones cargados."),
                    ("5. Deflector Magnético ISM Interestelar & Blindaje de Aniquilación", "Pantalla magnética de deflexión frontal armada para dispersar polvo espacial a velocidades relativistas.")
                },
                PropulsionMode.WarpDrive => new (string, string)[]
                {
                    ("1. Cavidad Cuántica Casimir Nanométrica (Gap d = 10 nm)", "Placas reflectantes paralelas calibradas a nivel submicrónico en cámara de ultra-vacío cuántico."),
                    ("2. Generador de Energía Exótica Negativa (ρ < 0 Estabilizado)", "Inyección de densidad de energía negativa para contraer el espaciotiempo sin romper la métrica."),
                    ("3. Resonancia Armónica del Anillo Toroidal de Curvatura (4.85 GHz)", "Armónicos de radiofrecuencia calibrados para moldear el tensor energía-momento de Alcubierre."),
                    ("4. Calibración Geodésica de Caída Libre (Inercial Cero: 0.00 g)", "Garantiza aceleración sentida exactamente nula (a^μ = 0) dentro del volumen plano de la burbuja."),
                    ("5. Escudo de Horizonte de Burbuja Métrica & Radiación Hawking", "Filtro de contención cuántica para absorber radiación de corrimiento al azul en la pared frontal.")
                },
                _ => new (string, string)[]
                {
                    ("1. Presurización Criogénica Tanques LOX / LH2 (90 K / 20 K a 3.2 bar)", "Tanques presurizados con helio gaseoso regulado. Válvulas de alivio en ciclo cerrado nominal."),
                    ("2. Enfriamiento & Purga de Turbobombas (Chilldown de Combustión)", "Flujo criogénico activo por las camisas térmicas para prevenir cavitación destructiva por gas."),
                    ("3. Soporte Vital & Atmósfera de Cabina (101.3 kPa, 21% O2)", "Presión normalizada a 1 atmósfera, reciclador de CO2 activo y sellado hermético verificado."),
                    ("4. Deflexión y Cardán de Toberas Gimbal (Actuadores Hidráulicos ±8°)", "Servomotores probados en todo el rango angular de vectorización de empuje. Respuesta instantánea."),
                    ("5. Secuencia Pirotécnica de Ignición TEA-TEB & Sensores", "Inyectores piezoeléctricos comprobados y mezcla de encendido químico espontáneo armada.")
                }
            };

            bool allChecked = true;
            for (int i = 0; i < 5; i++)
            {
                if (!preFlightChecks[i]) allChecked = false;

                GUILayout.BeginHorizontal(presetCardStyle, GUILayout.Height(62));

                GUI.color = preFlightChecks[i] ? new Color(0.2f, 1f, 0.5f) : new Color(1f, 0.75f, 0.2f);
                string btnText = preFlightChecks[i] ? "✅ SISTEMA GO" : "⚠️ REVISAR";
                if (GUILayout.Button(btnText, buttonSecondaryStyle, GUILayout.Width(130), GUILayout.Height(44)))
                {
                    preFlightChecks[i] = !preFlightChecks[i];
                }
                GUI.color = Color.white;

                GUILayout.Space(12);
                GUILayout.BeginVertical();
                GUILayout.Label($"<b>{checks[i].sysName}</b>", bodyStyle);
                GUILayout.Label($"<size=12><color=#A0B4C8>{checks[i].sysDesc}</color></size>", smallStyle);
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            GUILayout.Space(8);

            GUILayout.BeginHorizontal();

            GUI.color = new Color(0.3f, 0.85f, 1f);
            if (GUILayout.Button("⚡ AUTO-CHECK AUTOMÁTICO (VERIFICAR TODOS)", buttonSecondaryStyle, GUILayout.Width(350), GUILayout.Height(48)))
            {
                for (int i = 0; i < 5; i++) preFlightChecks[i] = true;
            }
            GUI.color = Color.white;

            GUILayout.FlexibleSpace();

            if (allChecked)
            {
                GUILayout.Label("<color=#00FF99><b>✅ 5/5 SUBSISTEMAS EN ESTADO 'GO'\nAUTORIZACIÓN DE DESPEGUE CONCEDIDA</b></color>", bodyStyle);
            }
            else
            {
                int passed = 0;
                for (int i = 0; i < 5; i++) if (preFlightChecks[i]) passed++;
                GUILayout.Label($"<color=orange><b>⚠️ ESTADO: {passed}/5 REVISADOS\nComplete la lista para habilitar ignición</b></color>", bodyStyle);
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            if (allChecked)
            {
                GUI.color = new Color(0.2f, 1f, 0.5f);
                if (GUILayout.Button("🚀 INICIAR SECUENCIA DE DESPEGUE (CUENTA REGRESIVA 3, 2, 1...)", buttonPrimaryStyle, GUILayout.Height(52)))
                {
                    StartLaunchCountdown();
                }
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = new Color(0.5f, 0.5f, 0.5f);
                GUILayout.Box("⚠️ VERIFIQUE TODOS LOS SUBSISTEMAS PARA DESPEGAR", buttonSecondaryStyle, GUILayout.Height(52));
                GUI.color = Color.white;
            }

            GUILayout.Space(16);
            if (GUILayout.Button("✖ Volver / Cancelar", buttonSecondaryStyle, GUILayout.Width(180), GUILayout.Height(52)))
            {
                currentUIState = SimulationUIState.MainMenu;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        /// <summary>
        /// Superposición cinematográfica de cuenta regresiva (T-3, T-2, T-1, ¡IGNICIÓN/DESPEGUE!).
        /// </summary>
        private void DrawLaunchCountdownOverlay()
        {
            float bannerW = 860f;
            float bannerH = 190f;
            float bannerX = (1920f - bannerW) * 0.5f;
            float bannerY = 280f;

            GUI.Box(new Rect(bannerX, bannerY, bannerW, bannerH), "", panelBoxStyle);

            GUILayout.BeginArea(new Rect(bannerX + 20, bannerY + 15, bannerW - 40, bannerH - 30));

            if (launchCountdownTimer > 0f)
            {
                int count = Mathf.CeilToInt(launchCountdownTimer);
                string phaseMsg = "";
                string colorTag = "#00FFFF";

                if (launchCountdownTimer > 2.0f)
                {
                    phaseMsg = (selectedPropulsion == PropulsionMode.Chemical)
                        ? "SECUENCIA DE IGNICIÓN INICIADA... PURGA DE VÁLVULAS Y CHILLDOWN OK"
                        : (selectedPropulsion == PropulsionMode.Antimatter)
                            ? "INYECCIÓN DE HAZ DE ANTIPROTONES... CONFINAMIENTO PENNING 12.4 T"
                            : "ENERGIZACIÓN DE CAVIDAD CASIMIR... FORMACIÓN DE TENSORES MÉTRICOS";
                    colorTag = "#00FFCC";
                }
                else if (launchCountdownTimer > 1.0f)
                {
                    phaseMsg = (selectedPropulsion == PropulsionMode.Chemical)
                        ? "PRESURIZACIÓN DE TANQUES LOX/LH2 AL 100%... ACTUADORES GIMBAL ARMADOS"
                        : (selectedPropulsion == PropulsionMode.Antimatter)
                            ? "SINCRONIZACIÓN DE BOBINAS DE CONFINAMIENTO... VACÍO ULTRA-ALTO NOMINAL"
                            : "RESONANCIA CUÁNTICA EN 4.85 GHz... BURBUJA DE ALCUBIERRE ESTABILIZADA";
                    colorTag = "#FFDD00";
                }
                else
                {
                    phaseMsg = (selectedPropulsion == PropulsionMode.Chemical)
                        ? "¡MÁXIMA PRESIÓN EN CÁMARA! DESENCLAVE DE PLATAFORMA DE LANZAMIENTO..."
                        : (selectedPropulsion == PropulsionMode.Antimatter)
                            ? "¡DESBLOQUEO DE TOBERA MAGNÉTICA! GENERACIÓN DE FLUJO PIÓNICO..."
                            : "¡CONTRACCIÓN ESPACIOTEMPORAL MÁXIMA! SALTO DE CURVATURA INMINENTE...";
                    colorTag = "#FF5533";
                }

                GUIStyle countStyle = new GUIStyle(titleStyle)
                {
                    fontSize = 58,
                    alignment = TextAnchor.MiddleCenter
                };

                GUILayout.Label($"<color={colorTag}><b>T - {count}</b></color>", countStyle);
                GUILayout.Space(4);
                GUILayout.Label($"<b>{phaseMsg}</b>", subtitleStyle);
            }
            else if (launchBannerFadeTimer > 0f)
            {
                GUIStyle igniteStyle = new GUIStyle(titleStyle)
                {
                    fontSize = 44,
                    alignment = TextAnchor.MiddleCenter
                };

                string igniteTitle = (selectedPropulsion == PropulsionMode.WarpDrive)
                    ? "<color=#00FFFF>🌌 ¡WARP ENGAGE! BURBUJA ESTABILIZADA (10.0c)</color>"
                    : "<color=#00FF99>🚀 ¡IGNICIÓN & DESPEGUE NOMINAL!</color>";

                string igniteSub = (selectedPropulsion == PropulsionMode.WarpDrive)
                    ? "MÉTRICA EN EXPANSIÓN TRASERA Y CONTRACCIÓN FRONTAL — 0.00 g SENTIDO EN CABINA"
                    : "PROPULSIÓN A PLENA POTENCIA — TRAYECTORIA EN CURSO HACIA EL DESTINO";

                GUILayout.Label(igniteTitle, igniteStyle);
                GUILayout.Space(4);
                GUILayout.Label($"<b>{igniteSub}</b>", subtitleStyle);
            }

            GUILayout.EndArea();
        }

        /// <summary>
        /// Dibuja etiquetas proyectadas en pantalla sobre cada planeta, hito espacial y zonas de peligro de radiación en el mapa 2D.
        /// </summary>
        private void DrawInteractiveBodyLabels()
        {
            if (currentPerspective != ViewPerspective.TacticalMap2D) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < celestialBodies.Count; i++)
            {
                var body = celestialBodies[i];
                if (body == null) continue;

                Vector3 screenP = cam.WorldToScreenPoint(body.transform.position);
                if (screenP.z > 0 && screenP.x >= 0 && screenP.x <= Screen.width && screenP.y >= 0 && screenP.y <= Screen.height)
                {
                    // Conversión a coordenadas virtuales 1920x1080
                    float vx = screenP.x * (1920f / Screen.width);
                    float vy = (Screen.height - screenP.y) * (1080f / Screen.height);

                    bool isTarget = (body == targetBody);
                    string labelText = isTarget ? $"▶ {body.bodyName}" : body.bodyName;
                    int labelWidth = Mathf.Max(100, labelText.Length * 9 + 18);
                    Rect labelRect = new Rect(vx - (labelWidth / 2f), vy + 16, labelWidth, 26);

                    GUI.color = isTarget ? Color.cyan : new Color(1f, 1f, 1f, 0.90f);
                    if (GUI.Button(labelRect, labelText, buttonSecondaryStyle))
                    {
                        SetDestination(i);
                    }
                    GUI.color = Color.white;

                    // Megagrafía de Zonas de Peligro Ambiental y Radiación (Triángulos y Círculos de Alerta)
                    if (body.bodyName.Contains("Tierra"))
                    {
                        Rect vanAllenRect = new Rect(vx - 145, vy + 46, 290, 24);
                        GUI.color = new Color(1f, 0.85f, 0.2f, 0.95f);
                        GUI.Box(vanAllenRect, "⚠️ ZONA DE RADIACIÓN: Cinturón Van Allen (20 mSv/h)", smallStyle);
                        GUI.color = Color.white;
                    }
                    else if (body.bodyName.Contains("Sol"))
                    {
                        Rect sunRadRect = new Rect(vx - 165, vy + 46, 330, 24);
                        GUI.color = new Color(1f, 0.70f, 0.1f, 0.95f);
                        GUI.Box(sunRadRect, "⚠️ RADIACIÓN: Viento Cósmico & Fulguraciones (1/r²)", smallStyle);
                        GUI.color = Color.white;

                        Rect sunThermRect = new Rect(vx - 165, vy + 72, 330, 24);
                        GUI.color = new Color(1f, 0.25f, 0.15f, 0.95f);
                        GUI.Box(sunThermRect, "🔴 PELIGRO TÉRMICO: Corona Solar (T > 2.500 K - Fusión)", smallStyle);
                        GUI.color = Color.white;
                    }
                    else if (body.bodyName.Contains("Júpiter"))
                    {
                        Rect jupHazardRect = new Rect(vx - 160, vy + 46, 320, 24);
                        GUI.color = new Color(1f, 0.35f, 0.1f, 0.95f);
                        GUI.Box(jupHazardRect, "⚠️ RADIACIÓN: Magnetosfera Sincrotrón (10-50 Sv/d)", smallStyle);
                        GUI.color = Color.white;
                    }
                    else if (body.bodyName.Contains("Ceres") || body.bodyName.Contains("Asteroide"))
                    {
                        Rect astHazardRect = new Rect(vx - 160, vy + 46, 320, 24);
                        GUI.color = new Color(1f, 0.3f, 0.3f, 0.95f);
                        GUI.Box(astHazardRect, "🔴 EROSIÓN ISM: Polvo de Asteroides (>35 km/s)", smallStyle);
                        GUI.color = Color.white;
                    }
                    else if (body.bodyName.Contains("Púlsar") || body.bodyName.Contains("PSR"))
                    {
                        Rect pulsarRect = new Rect(vx - 160, vy + 46, 320, 24);
                        GUI.color = new Color(0.95f, 0.3f, 1f, 0.95f);
                        GUI.Box(pulsarRect, "⚠️ RADIACIÓN: Haz Gamma Relativista (0.95 Sv/s)", smallStyle);
                        GUI.color = Color.white;
                    }
                    else if (body.bodyName.Contains("Agujero Negro") || body.bodyName.Contains("Cygnus"))
                    {
                        Rect bhRect = new Rect(vx - 160, vy + 46, 320, 24);
                        GUI.color = new Color(1f, 0.15f, 0.15f, 0.95f);
                        GUI.Box(bhRect, "🔴 DISCO DE ACRECIÓN: Mareas Gravitacionales 22g", smallStyle);
                        GUI.color = Color.white;
                    }
                }
            }
        }
    }
}
