using UnityEngine;
using UnityEngine.InputSystem;

namespace Alcubierre.Cockpit
{
    public enum ShipExplorationMode
    {
        SeatedPilot,
        FreeWalkInterior,
        DisembarkedExterior
    }

    public enum ShipZone
    {
        Bridge = 0,
        MidDeck = 1,
        Engineering = 2,
        Exterior = 3
    }

    /// <summary>
    /// Administrador maestro del ecosistema de Naves 3D (Interiores Multizona, Pantallas Diegéticas,
    /// Movimiento Libre en Primera Persona y Desembarco / EVA Exterior).
    /// </summary>
    public class CockpitManager : MonoBehaviour
    {
        [Header("Propulsión y Nave Activa")]
        public PropulsionMode activeMode = PropulsionMode.WarpDrive;

        [Header("Contenedores de Naves 3D")]
        public ChemicalCockpit chemicalCockpit;
        public AntimatterCockpit antimatterCockpit;
        public WarpCockpit warpCockpit;
        public CockpitExteriorView exteriorView;

        [Header("Control de Cámara y Exploración en Primera Persona")]
        public Camera povCamera;
        public float mouseSensitivity = 2.0f;
        public float pitchLimit = 55.0f;
        public float yawLimit = 75.0f;
        public bool isHeadLookActive = true;

        public ShipExplorationMode explorationMode = ShipExplorationMode.SeatedPilot;
        public ShipZone currentZone = ShipZone.Bridge;

        private float currentPitch = 10.0f;
        private float currentYaw = 0f;
        public float targetRestingPitch = 10.0f;

        private static readonly Vector3 SeatedEyePos = new Vector3(0f, 0.24f, 0.36f);
        private static readonly Vector3 DashboardFocusEyePos = new Vector3(0f, -0.02f, 0.88f);
        private Vector3 baseCameraPosition = SeatedEyePos;
        private Vector3 targetBaseCameraPosition = SeatedEyePos;

        // Navegación por Clic (Click-to-Move)
        private Vector3 clickMoveTarget;
        private bool hasClickMoveTarget = false;
        private GameObject clickTargetMarker;
        private Vector2 leftClickDownPos;
        private bool leftClickWasDragged = false;
        private bool leftMouseTracking = false;

        [Header("Efecto de Explosión / Sacudida Catastrófica")]
        public bool isCatastropheShaking = false;
        private float catastropheIntensity = 0f;

        [Header("Dinámica Relativista de FOV y Óptica Observacional")]
        public float targetFOV = 65.0f;

        public bool IsDisembarked => explorationMode == ShipExplorationMode.DisembarkedExterior;
        public bool IsFreeMoving => explorationMode != ShipExplorationMode.SeatedPilot;

        private void Awake()
        {
            if (povCamera == null) povCamera = Camera.main;
            BuildAllCockpits();
        }

        private void Start()
        {
            SetCockpitMode(activeMode);

            if (povCamera != null)
            {
                povCamera.transform.SetParent(transform, false);
                povCamera.transform.localPosition = baseCameraPosition;
                povCamera.transform.localRotation = Quaternion.Euler(targetRestingPitch, 0f, 0f);
                povCamera.fieldOfView = 65.0f;
            }
        }

        private void Update()
        {
            if (povCamera != null)
            {
                if (povCamera.transform.parent != transform)
                {
                    povCamera.transform.SetParent(transform, false);
                    povCamera.transform.localPosition = baseCameraPosition;
                    povCamera.transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
                }
                if (povCamera.orthographic)
                {
                    povCamera.orthographic = false;
                    povCamera.fieldOfView = targetFOV;
                    povCamera.nearClipPlane = 0.02f;
                    povCamera.farClipPlane = 1200f;
                }
                else
                {
                    povCamera.fieldOfView = Mathf.Lerp(povCamera.fieldOfView, targetFOV, Time.deltaTime * 3.5f);
                }
            }

            if (isHangarPreviewActive)
            {
                UpdateHangarPreviewCamera();
                return;
            }

            HandleMouselookAndWalk();
            UpdateCameraPosition();
        }

        private void UpdateCameraPosition()
        {
            if (povCamera == null) return;
            baseCameraPosition = Vector3.Lerp(baseCameraPosition, targetBaseCameraPosition, Time.deltaTime * 8.0f);

            Vector3 shake = Vector3.zero;
            if (explorationMode != ShipExplorationMode.DisembarkedExterior)
            {
                shake = exteriorView != null ? exteriorView.CurrentShakeOffset : Vector3.zero;
            }
            if (isCatastropheShaking)
            {
                shake += Random.insideUnitSphere * (0.09f * Mathf.Max(0.5f, catastropheIntensity));
            }
            povCamera.transform.localPosition = baseCameraPosition + shake;
        }

        private bool isHangarPreviewActive = false;
        private float hangarOrbitAngle = 28f;

        public void SetHangarPreviewMode(bool active, PropulsionMode mode)
        {
            isHangarPreviewActive = active;
            if (active)
            {
                gameObject.SetActive(true);
                SetCockpitMode(mode);
                ApplyShipExteriorState(true);
                if (exteriorView != null) exteriorView.SetDisembarkedState(false);

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.68f, 0.72f, 0.80f);
                if (povCamera != null)
                {
                    povCamera.transform.SetParent(transform, false);
                    povCamera.orthographic = false;
                    povCamera.fieldOfView = 46f;
                    povCamera.nearClipPlane = 0.05f;
                    povCamera.farClipPlane = 1500f;
                    povCamera.backgroundColor = new Color(0.015f, 0.022f, 0.042f);
                    povCamera.clearFlags = CameraClearFlags.SolidColor;
                }
            }
            else
            {
                ApplyShipExteriorState(explorationMode == ShipExplorationMode.DisembarkedExterior);
            }
        }

        private void UpdateHangarPreviewCamera()
        {
            if (povCamera == null) return;
            hangarOrbitAngle = (hangarOrbitAngle + 18f * Time.unscaledDeltaTime) % 360f;
            float rad = hangarOrbitAngle * Mathf.Deg2Rad;

            Vector3 focusTarget = activeMode switch
            {
                PropulsionMode.Chemical => new Vector3(0f, 5.2f, 0f),
                PropulsionMode.Antimatter => new Vector3(0f, 0.55f, -3.2f),
                _ => new Vector3(0f, 0.55f, -2.4f)
            };
            float radius = activeMode switch
            {
                PropulsionMode.Chemical => 21.5f,
                PropulsionMode.Antimatter => 18.5f,
                _ => 19.5f
            };
            float height = activeMode == PropulsionMode.Chemical ? 8.2f : 4.2f;

            Vector3 camLocal = focusTarget + new Vector3(Mathf.Sin(rad) * radius, height - focusTarget.y, Mathf.Cos(rad) * radius);
            povCamera.transform.localPosition = camLocal;
            povCamera.transform.localRotation = Quaternion.LookRotation((focusTarget - camLocal).normalized, Vector3.up);
        }

        public void TriggerCatastropheShake(bool active, float intensity = 1.0f)
        {
            isCatastropheShaking = active;
            catastropheIntensity = intensity;
        }

        public void LookAtDashboard()
        {
            if (explorationMode == ShipExplorationMode.DisembarkedExterior) BoardShip(false);
            hasClickMoveTarget = false;
            explorationMode = ShipExplorationMode.SeatedPilot;
            currentZone = ShipZone.Bridge;
            targetBaseCameraPosition = DashboardFocusEyePos;
            targetRestingPitch = 13.5f;
        }

        public void LookForward()
        {
            if (explorationMode == ShipExplorationMode.DisembarkedExterior) BoardShip(false);
            hasClickMoveTarget = false;
            explorationMode = ShipExplorationMode.SeatedPilot;
            currentZone = ShipZone.Bridge;
            targetBaseCameraPosition = SeatedEyePos;
            targetRestingPitch = 10.0f;
        }

        public void ToggleMoveMode()
        {
            hasClickMoveTarget = false;
            if (explorationMode == ShipExplorationMode.SeatedPilot)
            {
                explorationMode = ShipExplorationMode.FreeWalkInterior;
                targetBaseCameraPosition = new Vector3(0f, 0.28f, -0.05f);
                baseCameraPosition = targetBaseCameraPosition;
                currentPitch = 6f;
                currentYaw = 175f;
            }
            else if (explorationMode == ShipExplorationMode.FreeWalkInterior)
            {
                LookForward();
                baseCameraPosition = SeatedEyePos;
                currentYaw = 0f;
                currentPitch = 10f;
            }
            else
            {
                BoardShip(true);
            }
        }

        public void VisitZone(ShipZone zone)
        {
            hasClickMoveTarget = false;
            if (zone == ShipZone.Exterior)
            {
                DisembarkShip();
                return;
            }

            if (explorationMode == ShipExplorationMode.DisembarkedExterior)
            {
                BoardShip(zone != ShipZone.Bridge);
            }

            currentZone = zone;
            switch (zone)
            {
                case ShipZone.Bridge:
                    explorationMode = ShipExplorationMode.SeatedPilot;
                    targetBaseCameraPosition = SeatedEyePos;
                    baseCameraPosition = SeatedEyePos;
                    targetRestingPitch = 10.0f;
                    currentPitch = 10f;
                    currentYaw = 0f;
                    break;

                case ShipZone.MidDeck:
                    explorationMode = ShipExplorationMode.FreeWalkInterior;
                    targetBaseCameraPosition = new Vector3(-0.28f, 0.28f, -2.55f);
                    baseCameraPosition = targetBaseCameraPosition;
                    currentPitch = 4f;
                    currentYaw = 138f;
                    break;

                case ShipZone.Engineering:
                    explorationMode = ShipExplorationMode.FreeWalkInterior;
                    targetBaseCameraPosition = new Vector3(0.28f, 0.28f, -6.95f);
                    baseCameraPosition = targetBaseCameraPosition;
                    currentPitch = 4f;
                    currentYaw = -152f;
                    break;
            }
        }

        private float lastDisembarkChangeTime = -10f;

        public void ToggleDisembark()
        {
            if (Time.unscaledTime - lastDisembarkChangeTime < 0.25f) return;
            lastDisembarkChangeTime = Time.unscaledTime;
            if (explorationMode == ShipExplorationMode.DisembarkedExterior)
            {
                BoardShip(false);
            }
            else
            {
                DisembarkShip();
            }
        }

        public void DisembarkShip()
        {
            hasClickMoveTarget = false;
            explorationMode = ShipExplorationMode.DisembarkedExterior;
            currentZone = ShipZone.Exterior;

            ApplyShipExteriorState(true);
            if (exteriorView != null) exteriorView.SetDisembarkedState(true);

            Vector3 spawnPos;
            if (activeMode == PropulsionMode.Chemical)
            {
                spawnPos = new Vector3(8.5f, 0.35f, -10.5f);
                currentYaw = -36f;
                currentPitch = 15f;
            }
            else if (activeMode == PropulsionMode.WarpDrive)
            {
                spawnPos = new Vector3(9.5f, 1.4f, -11.2f);
                currentYaw = -36f;
                currentPitch = 2f;
            }
            else
            {
                spawnPos = new Vector3(7.6f, 1.1f, -10.5f);
                currentYaw = -34f;
                currentPitch = 2f;
            }
            baseCameraPosition = spawnPos;
            targetBaseCameraPosition = spawnPos;
        }

        public void BoardShip(bool keepWalking = false)
        {
            hasClickMoveTarget = false;
            explorationMode = keepWalking ? ShipExplorationMode.FreeWalkInterior : ShipExplorationMode.SeatedPilot;
            ApplyShipExteriorState(false);
            if (exteriorView != null) exteriorView.SetDisembarkedState(false);

            if (keepWalking)
            {
                currentZone = ShipZone.Engineering;
                targetBaseCameraPosition = new Vector3(0.35f, 0.28f, -7.85f);
                baseCameraPosition = targetBaseCameraPosition;
                currentYaw = -125f;
                currentPitch = 4f;
            }
            else
            {
                currentZone = ShipZone.Bridge;
                targetBaseCameraPosition = SeatedEyePos;
                baseCameraPosition = SeatedEyePos;
                targetRestingPitch = 10.0f;
                currentPitch = 10f;
                currentYaw = 0f;
            }
        }

        private void ApplyShipExteriorState(bool showExterior)
        {
            if (chemicalCockpit != null) chemicalCockpit.SetExteriorViewMode(showExterior);
            if (antimatterCockpit != null) antimatterCockpit.SetExteriorViewMode(showExterior);
            if (warpCockpit != null) warpCockpit.SetExteriorViewMode(showExterior);
        }

        public string GetCurrentZoneDisplayName()
        {
            return currentZone switch
            {
                ShipZone.Bridge => "Puente de Mando",
                ShipZone.MidDeck => activeMode == PropulsionMode.WarpDrive
                    ? "Observatorio Cuántico"
                    : (activeMode == PropulsionMode.Antimatter ? "Corredor Radiológico" : "Módulo Habitacional"),
                ShipZone.Engineering => activeMode == PropulsionMode.WarpDrive
                    ? "Anillos Casimir & Esclusa"
                    : (activeMode == PropulsionMode.Antimatter ? "Reactor p-p̄ & Esclusa" : "Turbobombas & Esclusa"),
                ShipZone.Exterior => (exteriorView != null && exteriorView.IsOnSolidGround())
                    ? "Exterior (Superficie)"
                    : "Exterior (Paseo EVA)",
                _ => "Puente de Mando"
            };
        }

        public void BuildAllCockpits()
        {
            if (chemicalCockpit == null)
            {
                GameObject chemObj = new GameObject("Cockpit_Quimica");
                chemObj.transform.SetParent(transform, false);
                chemicalCockpit = chemObj.AddComponent<ChemicalCockpit>();
                chemicalCockpit.BuildCockpit();
            }

            if (antimatterCockpit == null)
            {
                GameObject antiObj = new GameObject("Cockpit_Antimateria");
                antiObj.transform.SetParent(transform, false);
                antimatterCockpit = antiObj.AddComponent<AntimatterCockpit>();
                antimatterCockpit.BuildCockpit();
            }

            if (warpCockpit == null)
            {
                GameObject warpObj = new GameObject("Cockpit_Warp");
                warpObj.transform.SetParent(transform, false);
                warpCockpit = warpObj.AddComponent<WarpCockpit>();
                warpCockpit.BuildCockpit();
            }

            if (exteriorView == null)
            {
                GameObject extObj = new GameObject("Cockpit_ExteriorView");
                extObj.transform.SetParent(transform, false);
                exteriorView = extObj.AddComponent<CockpitExteriorView>();
                exteriorView.Initialize(transform, povCamera);
            }

            GameObject keyLightObj = new GameObject("Cockpit_KeyLight");
            keyLightObj.transform.SetParent(transform, false);
            keyLightObj.transform.localPosition = new Vector3(0f, 2.5f, 0.5f);
            keyLightObj.transform.localRotation = Quaternion.Euler(35f, 20f, 0f);
            Light keyLight = keyLightObj.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1f, 0.98f, 0.95f);
            keyLight.intensity = 1.15f;

            GameObject consoleKeyLightObj = new GameObject("Cockpit_ConsoleKeyLight");
            consoleKeyLightObj.transform.SetParent(transform, false);
            consoleKeyLightObj.transform.localPosition = new Vector3(0f, 1.8f, -0.1f);
            consoleKeyLightObj.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            Light conKeyLight = consoleKeyLightObj.AddComponent<Light>();
            conKeyLight.type = LightType.Directional;
            conKeyLight.color = new Color(0.96f, 0.98f, 1.0f);
            conKeyLight.intensity = 1.35f;

            ShipGeometryHelper.CreateZoneLight(transform, "Cockpit_DashboardFillLight", new Vector3(0f, 0.35f, 1.15f), new Color(0.92f, 0.96f, 1.0f), 2.2f, 6.0f);
            ShipGeometryHelper.CreateZoneLight(transform, "Cockpit_OverheadDomeLight", new Vector3(0f, 1.1f, 1.2f), new Color(0.95f, 0.95f, 1.0f), 1.8f, 6.0f);
        }

        public void SetCockpitMode(PropulsionMode mode)
        {
            activeMode = mode;

            if (chemicalCockpit != null) chemicalCockpit.gameObject.SetActive(mode == PropulsionMode.Chemical);
            if (antimatterCockpit != null) antimatterCockpit.gameObject.SetActive(mode == PropulsionMode.Antimatter);
            if (warpCockpit != null) warpCockpit.gameObject.SetActive(mode == PropulsionMode.WarpDrive);

            ApplyShipExteriorState(explorationMode == ShipExplorationMode.DisembarkedExterior);
        }

        private void HandleMouselookAndWalk()
        {
            if (povCamera == null) return;

            bool shouldRotate = false;
            Vector2 mouseDelta = Vector2.zero;
            Vector2 mouseScreenPos = Vector2.zero;
            bool leftDown = false;
            bool leftHeld = false;
            bool leftUp = false;

            if (Mouse.current != null)
            {
                mouseScreenPos = Mouse.current.position.ReadValue();
                mouseDelta = Mouse.current.delta.ReadValue() * 0.14f;
                leftDown = Mouse.current.leftButton.wasPressedThisFrame;
                leftHeld = Mouse.current.leftButton.isPressed;
                leftUp = Mouse.current.leftButton.wasReleasedThisFrame;
                shouldRotate = Mouse.current.rightButton.isPressed;
            }
            else
            {
                try
                {
                    mouseScreenPos = Input.mousePosition;
                    leftDown = Input.GetMouseButtonDown(0);
                    leftHeld = Input.GetMouseButton(0);
                    leftUp = Input.GetMouseButtonUp(0);
                    shouldRotate = Input.GetMouseButton(1);
                    mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.0f;
                }
                catch { }
            }

            // Diferenciar entre clic limpio (para desplazarse) vs arrastre con clic izquierdo (para girar la vista)
            bool pointerOverHUD = IsPointerOverUIBars(mouseScreenPos);
            if (leftDown && !pointerOverHUD)
            {
                leftClickDownPos = mouseScreenPos;
                leftClickWasDragged = false;
                leftMouseTracking = true;
            }
            if (leftHeld && leftMouseTracking)
            {
                if (Vector2.Distance(mouseScreenPos, leftClickDownPos) > 6.5f)
                {
                    leftClickWasDragged = true;
                    shouldRotate = true;
                }
            }
            if (leftUp && leftMouseTracking)
            {
                leftMouseTracking = false;
                if (!leftClickWasDragged && !pointerOverHUD)
                {
                    HandleClickNavigation(mouseScreenPos);
                }
            }

            // Giro con Q/E cuando el jugador está moviéndose por la nave o en el exterior
            float keyTurn = 0f;
            if (Keyboard.current != null && explorationMode != ShipExplorationMode.SeatedPilot)
            {
                if (Keyboard.current.qKey.isPressed) keyTurn -= 1f;
                if (Keyboard.current.eKey.isPressed) keyTurn += 1f;
            }

            // Control de camara con Stick Derecho del mando (Xbox / PlayStation) cuando el puntero virtual esta apagado
            Vector2 gpLook = Vector2.zero;
            bool gpPointerActive = GamepadVirtualCursor.Instance != null && GamepadVirtualCursor.Instance.IsPointerActive;
            if (!gpPointerActive && GamepadVirtualCursor.Instance != null && GamepadVirtualCursor.Instance.IsGamepadConnected)
            {
                gpLook = GamepadVirtualCursor.Instance.ReadRightStickFiltered();
            }

            if (explorationMode == ShipExplorationMode.SeatedPilot)
            {
                if (shouldRotate && mouseDelta.sqrMagnitude > 0.0001f)
                {
                    currentYaw = Mathf.Clamp(currentYaw + mouseDelta.x * mouseSensitivity, -yawLimit, yawLimit);
                    currentPitch = Mathf.Clamp(currentPitch - mouseDelta.y * mouseSensitivity, -pitchLimit * 0.8f, pitchLimit);
                }
                else if (gpLook.sqrMagnitude > 0.001f)
                {
                    currentYaw = Mathf.Clamp(currentYaw + gpLook.x * 110f * Time.deltaTime, -yawLimit, yawLimit);
                    currentPitch = Mathf.Clamp(currentPitch - gpLook.y * 85f * Time.deltaTime, -pitchLimit * 0.8f, pitchLimit);
                }
                else if (!shouldRotate)
                {
                    currentYaw = Mathf.Lerp(currentYaw, 0f, Time.deltaTime * 3.5f);
                    currentPitch = Mathf.Lerp(currentPitch, targetRestingPitch, Time.deltaTime * 3.5f);
                }
            }
            else
            {
                if (shouldRotate && mouseDelta.sqrMagnitude > 0.0001f)
                {
                    currentYaw += mouseDelta.x * mouseSensitivity;
                    currentPitch = Mathf.Clamp(currentPitch - mouseDelta.y * mouseSensitivity, -75f, 75f);
                }
                if (gpLook.sqrMagnitude > 0.001f)
                {
                    currentYaw += gpLook.x * 125f * Time.deltaTime;
                    currentPitch = Mathf.Clamp(currentPitch - gpLook.y * 95f * Time.deltaTime, -75f, 75f);
                }
                if (Mathf.Abs(keyTurn) > 0.01f)
                {
                    currentYaw += keyTurn * 95f * Time.deltaTime;
                }
            }

            povCamera.transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

            if (explorationMode != ShipExplorationMode.SeatedPilot)
            {
                HandleWalkInput();
            }
            UpdateClickTargetMarker();
        }

        private static bool IsPointerOverUIBars(Vector2 screenPos)
        {
            if (Screen.height <= 0) return false;
            float normY = screenPos.y / Screen.height;
            // Evitar clicks sobre barra superior (tasa temporal/alertas) o dock inferior de nave
            return (normY < 0.145f || normY > 0.935f);
        }

        private void HandleClickNavigation(Vector2 mouseScreenPos)
        {
            if (povCamera == null) return;
            Ray ray = povCamera.ScreenPointToRay(mouseScreenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 55f, ~0, QueryTriggerInteraction.Collide))
            {
                return;
            }

            ShipClickZoneTarget target = hit.collider.GetComponent<ShipClickZoneTarget>() ?? hit.collider.GetComponentInParent<ShipClickZoneTarget>();
            if (target == null) return;

            switch (target.action)
            {
                case ShipClickAction.VisitZone:
                    VisitZone((ShipZone)Mathf.Clamp(target.targetZoneIndex, 0, 3));
                    return;

                case ShipClickAction.ToggleDisembark:
                    ToggleDisembark();
                    return;

                case ShipClickAction.SeatPilot:
                    VisitZone(ShipZone.Bridge);
                    return;

                case ShipClickAction.FocusConsole:
                    LookAtDashboard();
                    return;

                case ShipClickAction.MoveToPoint:
                    if (explorationMode == ShipExplorationMode.SeatedPilot)
                    {
                        explorationMode = ShipExplorationMode.FreeWalkInterior;
                    }
                    Vector3 localHit = transform.InverseTransformPoint(hit.point);
                    localHit = ClampPositionForActiveShip(localHit);
                    clickMoveTarget = localHit;
                    hasClickMoveTarget = true;
                    break;
            }
        }

        private Vector3 ClampPositionForActiveShip(Vector3 candidate)
        {
            if (explorationMode == ShipExplorationMode.FreeWalkInterior)
            {
                candidate.z = Mathf.Clamp(candidate.z, -9.2f, 0.85f);
                bool inDoorway = (Mathf.Abs(candidate.z - (-0.35f)) < 0.36f) || (Mathf.Abs(candidate.z - (-5.75f)) < 0.36f);
                float roomMaxX = activeMode == PropulsionMode.WarpDrive ? 1.85f : (activeMode == PropulsionMode.Antimatter ? 0.72f : 0.90f);
                float doorMaxX = activeMode == PropulsionMode.WarpDrive ? 0.85f : (activeMode == PropulsionMode.Antimatter ? 0.36f : 0.42f);
                float maxX = inDoorway ? doorMaxX : roomMaxX;
                candidate.x = Mathf.Clamp(candidate.x, -maxX, maxX);
                candidate.y = 0.28f;
            }
            else if (explorationMode == ShipExplorationMode.DisembarkedExterior)
            {
                bool onGround = exteriorView != null && exteriorView.IsOnSolidGround();
                candidate.y = onGround ? 0.35f : Mathf.Clamp(candidate.y, -10f, 14f);
                Vector2 flat = new Vector2(candidate.x, candidate.z + 2.5f);
                if (flat.magnitude > 24f)
                {
                    flat = flat.normalized * 24f;
                    candidate.x = flat.x;
                    candidate.z = flat.y - 2.5f;
                }
            }
            return candidate;
        }

        private void UpdateClickTargetMarker()
        {
            if (!hasClickMoveTarget)
            {
                if (clickTargetMarker != null && clickTargetMarker.activeSelf) clickTargetMarker.SetActive(false);
                return;
            }
            if (clickTargetMarker == null)
            {
                clickTargetMarker = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "ClickNav_Ring", transform, Vector3.zero, new Vector3(0.45f, 0.015f, 0.45f), CockpitMaterialPalette.MatCasimirWarpCore);
            }
            clickTargetMarker.SetActive(true);
            clickTargetMarker.transform.localPosition = new Vector3(clickMoveTarget.x, explorationMode == ShipExplorationMode.FreeWalkInterior ? -0.96f : -1.52f, clickMoveTarget.z);
        }

        private void HandleWalkInput()
        {
            float moveX = 0f;
            float moveZ = 0f;
            float moveY = 0f;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX += 1f;
                if (Keyboard.current.tKey.isPressed || Keyboard.current.pageUpKey.isPressed) moveY += 1f;
                if (Keyboard.current.gKey.isPressed || Keyboard.current.pageDownKey.isPressed) moveY -= 1f;
            }
            else
            {
                try
                {
                    moveX = Input.GetAxisRaw("Horizontal");
                    moveZ = Input.GetAxisRaw("Vertical");
                }
                catch { }
            }

            // Movimiento autonomo con Stick Izquierdo del mando (y RB/LB para subir/bajar en EVA)
            bool gpPointerActive = GamepadVirtualCursor.Instance != null && GamepadVirtualCursor.Instance.IsPointerActive;
            if (!gpPointerActive && GamepadVirtualCursor.Instance != null && GamepadVirtualCursor.Instance.IsGamepadConnected)
            {
                Vector2 lStick = GamepadVirtualCursor.Instance.ReadLeftStickFiltered();
                if (lStick.sqrMagnitude > 0.001f)
                {
                    moveX += lStick.x;
                    moveZ += lStick.y;
                }
                if (Gamepad.current != null)
                {
                    if (Gamepad.current.rightShoulder.isPressed) moveY += 1f;
                    if (Gamepad.current.leftShoulder.isPressed) moveY -= 1f;
                }
            }

            bool hasKeyWalk = Mathf.Abs(moveX) >= 0.01f || Mathf.Abs(moveZ) >= 0.01f || Mathf.Abs(moveY) >= 0.01f;
            if (hasKeyWalk)
            {
                hasClickMoveTarget = false;
            }

            Vector3 next = targetBaseCameraPosition;
            if (hasKeyWalk)
            {
                Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
                Vector3 forward = yawRot * Vector3.forward;
                Vector3 right = yawRot * Vector3.right;
                Vector3 inputDir = (forward * moveZ + right * moveX);
                if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

                float speed = (explorationMode == ShipExplorationMode.DisembarkedExterior) ? 6.5f : 3.2f;
                next += inputDir * (speed * Time.deltaTime);
                if (explorationMode == ShipExplorationMode.DisembarkedExterior && !(exteriorView != null && exteriorView.IsOnSolidGround()))
                {
                    next.y += moveY * speed * Time.deltaTime;
                }
            }
            else if (hasClickMoveTarget)
            {
                float speed = (explorationMode == ShipExplorationMode.DisembarkedExterior) ? 6.8f : 3.6f;
                next = Vector3.MoveTowards(targetBaseCameraPosition, clickMoveTarget, speed * Time.deltaTime);
                if (Vector3.Distance(next, clickMoveTarget) < 0.08f)
                {
                    next = clickMoveTarget;
                    hasClickMoveTarget = false;
                }
            }
            else
            {
                return;
            }

            next = ClampPositionForActiveShip(next);

            if (explorationMode == ShipExplorationMode.DisembarkedExterior)
            {
                if (Mathf.Abs(next.x) < 1.9f && next.z > -7.5f && next.z < 3.5f && next.y < 2.8f && next.y > -1.5f)
                {
                    next = targetBaseCameraPosition;
                    hasClickMoveTarget = false;
                }
            }
            else if (explorationMode == ShipExplorationMode.FreeWalkInterior)
            {
                if (next.z > -0.35f) currentZone = ShipZone.Bridge;
                else if (next.z > -5.75f) currentZone = ShipZone.MidDeck;
                else currentZone = ShipZone.Engineering;
            }

            targetBaseCameraPosition = next;
            baseCameraPosition = next;
        }

        public void SetTargetDestination(string name, Color color, bool canLand = true)
        {
            if (exteriorView != null)
            {
                exteriorView.SetTargetDestination(name, color, canLand);
            }
        }

        public void EnableCockpitPOV()
        {
            gameObject.SetActive(true);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.65f, 0.72f);
            if (povCamera != null)
            {
                povCamera.transform.SetParent(transform, false);
                povCamera.transform.localPosition = baseCameraPosition;
                povCamera.transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
                povCamera.orthographic = false;
                povCamera.fieldOfView = 65.0f;
                povCamera.nearClipPlane = 0.02f;
                povCamera.farClipPlane = 2500f;
            }
        }

        public void DisableCockpitPOV()
        {
            RenderSettings.ambientLight = Color.white;
            if (povCamera != null)
            {
                povCamera.transform.SetParent(null);
                povCamera.orthographic = true;
                povCamera.backgroundColor = new Color(0.004f, 0.005f, 0.010f);
                povCamera.clearFlags = CameraClearFlags.SolidColor;
                povCamera.nearClipPlane = 0.1f;
                povCamera.farClipPlane = 500f;
                povCamera.transform.position = new Vector3(0f, 0f, -10f);
                povCamera.transform.rotation = Quaternion.identity;
            }
            currentPitch = 0f;
            currentYaw = 0f;
            gameObject.SetActive(false);
        }

        public void UpdateActiveCockpitTelemetry(in ShipTelemetrySnapshot snapshot, bool isWarning, bool isCritical)
        {
            // Modulación física del FOV ("pop" / expansión de campo de visión) según velocidad real y relatividad
            double speedAbs = System.Math.Abs(snapshot.currentVelocityKms);
            bool hasMotion = snapshot.isFlying && speedAbs > 0.01;
            if (hasMotion && explorationMode != ShipExplorationMode.DisembarkedExterior)
            {
                if (activeMode == PropulsionMode.WarpDrive)
                {
                    float wNorm = Mathf.Clamp01((float)snapshot.velocityFractionC / 10.0f);
                    targetFOV = Mathf.Lerp(65.0f, 92.0f, wNorm);
                }
                else if (activeMode == PropulsionMode.Antimatter)
                {
                    // Relatividad Especial: a mayores fracciones de c (v/c), el campo visual aparente se expande (aberración relativista)
                    float beta = Mathf.Clamp01((float)snapshot.velocityFractionC);
                    targetFOV = Mathf.Lerp(65.0f, 90.0f, Mathf.Clamp01(beta / 0.45f));
                }
                else
                {
                    float chemNorm = Mathf.Clamp01((float)(speedAbs / 25.0));
                    targetFOV = Mathf.Lerp(65.0f, 75.0f, chemNorm);
                }
            }
            else
            {
                targetFOV = 65.0f;
            }

            if (exteriorView != null)
            {
                exteriorView.UpdateFlightTelemetry(
                    snapshot.isFlying,
                    snapshot.flightProgress,
                    snapshot.velocityFractionC,
                    snapshot.feltGForce,
                    activeMode,
                    snapshot.courseDeviationDeg,
                    snapshot.pitchDeviationDeg,
                    snapshot.currentVelocityKms,
                    snapshot.isISMDeflectorActive,
                    snapshot.elapsedTimeEarthSec,
                    snapshot.distanceCoveredKm,
                    snapshot.distanceToSunAU
                );
            }

            switch (activeMode)
            {
                case PropulsionMode.Chemical:
                    if (chemicalCockpit != null && chemicalCockpit.gameObject.activeSelf)
                    {
                        chemicalCockpit.UpdateTelemetryVisuals(snapshot.fuelFraction, (float)snapshot.currentVelocityKms, (float)snapshot.feltGForce, isWarning, isCritical);
                        chemicalCockpit.UpdateDiegeticTelemetry(snapshot);
                    }
                    break;

                case PropulsionMode.Antimatter:
                    if (antimatterCockpit != null && antimatterCockpit.gameObject.activeSelf)
                    {
                        antimatterCockpit.UpdateTelemetryVisuals(snapshot.fuelFraction, (float)snapshot.velocityFractionC, (float)snapshot.feltGForce, snapshot.radiationDose_mSv, isWarning, isCritical);
                        antimatterCockpit.UpdateDiegeticTelemetry(snapshot);
                    }
                    break;

                case PropulsionMode.WarpDrive:
                    if (warpCockpit != null && warpCockpit.gameObject.activeSelf)
                    {
                        warpCockpit.UpdateTelemetryVisuals((float)snapshot.velocityFractionC, snapshot.isFlying, isWarning, isCritical);
                        warpCockpit.UpdateDiegeticTelemetry(snapshot);
                    }
                    break;
            }
        }
    }
}
