using UnityEngine;

namespace Alcubierre.Cockpit
{
    /// <summary>
    /// Modelado 3D procedural completo de la Nave Relativista de Antimateria (Valkyrie):
    /// - Arquitectura ESTRECHA, REDUCIDA Y BLINDADA (~2.0m de ancho en cuña táctica de tungsteno):
    ///   Puente Blindado en Cuña, Corredor Estrecho de Protección Radiológica (tanques de agua) y Cámara del Reactor p-p̄ + Esclusa.
    /// - 4 pantallas negras diegéticas sin obstrucciones (Nav, Penning/Piones, Radiación y Sonar Táctico 2D).
    /// - Modelo exterior 3D completo suspendido en Cuna Electromagnética Orbital (no despega desde suelo terrestre).
    /// </summary>
    public class AntimatterCockpit : MonoBehaviour
    {
        [Header("Referencias de Indicadores Dinámicos")]
        public Transform antimatterPlasmaCore;
        public Light plasmaCoreLight;
        public Transform relativisticSpeedNeedle;
        public Transform gMeterNeedle;
        public Transform navScreenMesh;
        public Transform magneticCoilRings;
        public Renderer radiationGeigerLed;

        [Header("Módulos Interior / Exterior y Pantallas Integradas")]
        public GameObject interiorRoot;
        public GameObject exteriorRoot;
        public CockpitDiegeticUI diegeticUI;

        private Vector3 initialPlasmaScale;
        private Transform aftReactorCore;
        private Transform aftReactorRings;
        private Transform exteriorPionExhaust;
        private GameObject orbitalLaunchCradle;

        public void BuildCockpit()
        {
            gameObject.name = "Cockpit_Antimateria_Valkyrie";
            CockpitMaterialPalette.InitializePalette();

            interiorRoot = new GameObject("Antimatter_Interior_Root");
            interiorRoot.transform.SetParent(transform, false);

            exteriorRoot = new GameObject("Antimatter_Exterior_Root");
            exteriorRoot.transform.SetParent(transform, false);

            BuildInteriorZones(interiorRoot.transform);
            BuildExteriorShip(exteriorRoot.transform);
            BuildDiegeticDisplays(interiorRoot.transform);

            SetExteriorViewMode(false);
        }

        private void BuildInteriorZones(Transform root)
        {
            Material matHull = CockpitMaterialPalette.MatTungstenCarbon;
            Material matConsole = CockpitMaterialPalette.MatConsoleDark;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matGlass = CockpitMaterialPalette.MatGoldAmberGlass;
            Material matPlasma = CockpitMaterialPalette.MatAntimatterPlasma;
            Material matDark = CockpitMaterialPalette.MatDarkMetal;
            Material matHazard = CockpitMaterialPalette.MatHazardAmber;
            Material matScreen = CockpitMaterialPalette.MatScreenBlack;

            // =====================================================================
            // ZONA 1: PUENTE TÁCTICO REDUCIDO EN CUÑA DE TUNGSTENO (Ancho ~2.0m)
            // =====================================================================
            GameObject bridgeFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Floor", root, new Vector3(0f, -1.06f, 1.20f), new Vector3(2.05f, 0.14f, 3.2f), matAccent);
            ShipGeometryHelper.MakeClickable(bridgeFloor, ShipClickAction.MoveToPoint, 0, "Suelo Puente Valkyrie");

            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_BridgeToBioLab", -0.35f, 2.05f, 0.96f, -1.02f, 1.22f, 0.22f, matHull, matHazard);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_MidDeck", new Vector3(0f, 0.05f, -0.35f), new Vector3(0.95f, 1.85f, 0.35f), ShipClickAction.VisitZone, 1, "Ir a Corredor Radiológico");

            // Paredes en cuña estrecha
            GameObject leftWall = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftWedgeWall", root, new Vector3(-1.02f, 0.15f, 1.20f), new Vector3(0.18f, 2.35f, 3.1f), matHull);
            leftWall.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
            GameObject rightWall = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightWedgeWall", root, new Vector3(1.02f, 0.15f, 1.20f), new Vector3(0.18f, 2.35f, 3.1f), matHull);
            rightWall.transform.localRotation = Quaternion.Euler(0f, -8f, 0f);

            // Conductos de plasma piónico violeta por el techo estrecho
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Plasma_Conduit_L", root, new Vector3(-0.78f, 0.92f, 1.25f), new Vector3(0.05f, 1.5f, 0.05f), matPlasma).transform.localRotation = Quaternion.Euler(90f, 8f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Plasma_Conduit_R", root, new Vector3(0.78f, 0.92f, 1.25f), new Vector3(0.05f, 1.5f, 0.05f), matPlasma).transform.localRotation = Quaternion.Euler(90f, -8f, 0f);

            GameObject ceiling = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Ceiling", root, new Vector3(0f, 1.20f, 1.25f), new Vector3(1.85f, 0.14f, 2.95f), matHull);
            ceiling.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);

            // Marcos frontales en cuña con ventana polarizada dorada libre (Y = +0.12 a +1.00)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontCanopyArch", root, new Vector3(0f, 1.05f, 2.65f), new Vector3(1.65f, 0.14f, 0.22f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontBottomArch", root, new Vector3(0f, 0.12f, 2.75f), new Vector3(1.85f, 0.10f, 0.20f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontAmberGlass", root, new Vector3(0f, 0.58f, 2.70f), new Vector3(1.70f, 0.85f, 0.03f), matGlass);

            // Consola BAJA en cuña (Y = -0.74 -> tope en -0.52) para no tapar las 4 pantallas negras
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Dashboard_Base", root, new Vector3(0f, -0.74f, 1.72f), new Vector3(1.85f, 0.44f, 0.92f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontLowerBulkhead", root, new Vector3(0f, -0.92f, 2.05f), new Vector3(1.95f, 0.48f, 0.15f), matHull);

            // 4 Pantallas Negras sin obstrucciones
            GameObject navBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Bezel", root, new Vector3(-0.24f, -0.22f, 1.62f), new Vector3(0.68f, 0.42f, 0.04f), matConsole);
            navBezel.transform.localRotation = Quaternion.Euler(15f, 3f, 0f);
            GameObject navScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Display", root, new Vector3(-0.24f, -0.22f, 1.61f), new Vector3(0.65f, 0.39f, 0.02f), matScreen);
            navScreen.transform.localRotation = Quaternion.Euler(15f, 3f, 0f);
            ShipGeometryHelper.MakeClickable(navScreen, ShipClickAction.FocusConsole, 0, "Enfocar Navegación Relativista");
            navScreenMesh = navScreen.transform;

            GameObject radarBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Bezel", root, new Vector3(0.32f, -0.22f, 1.62f), new Vector3(0.39f, 0.38f, 0.04f), matConsole);
            radarBezel.transform.localRotation = Quaternion.Euler(15f, -5f, 0f);
            GameObject radarScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Backing", root, new Vector3(0.32f, -0.22f, 1.61f), new Vector3(0.36f, 0.35f, 0.02f), matScreen);
            radarScreen.transform.localRotation = Quaternion.Euler(15f, -5f, 0f);
            ShipGeometryHelper.MakeClickable(radarScreen, ShipClickAction.FocusConsole, 0, "Enfocar Sonar 2D");

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftConsole_Backing", root, new Vector3(-0.74f, -0.25f, 1.46f), new Vector3(0.36f, 0.28f, 0.03f), matScreen).transform.localRotation = Quaternion.Euler(16f, 24f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightConsole_Backing", root, new Vector3(0.74f, -0.25f, 1.46f), new Vector3(0.36f, 0.28f, 0.03f), matScreen).transform.localRotation = Quaternion.Euler(16f, -24f, 0f);

            // Mini Trampa Penning frontal izquierda junto al mamparo
            GameObject trapStand = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "PenningTrap_Stand", root, new Vector3(-0.84f, -0.68f, 1.25f), new Vector3(0.24f, 0.20f, 0.24f), matConsole);
            GameObject coilParent = new GameObject("SuperconductingCoils");
            coilParent.transform.SetParent(trapStand.transform, false);
            coilParent.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            magneticCoilRings = coilParent.transform;
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Coil_Mid", coilParent.transform, Vector3.zero, new Vector3(0.78f, 0.08f, 0.78f), matHull);
            GameObject plasmaSphere = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Antimatter_Plasma_Core", coilParent.transform, Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), matPlasma);
            antimatterPlasmaCore = plasmaSphere.transform;
            initialPlasmaScale = antimatterPlasmaCore.localScale;
            plasmaCoreLight = ShipGeometryHelper.CreateZoneLight(plasmaSphere.transform, "PlasmaCore_PointLight", Vector3.zero, new Color(0.85f, 0.25f, 1.0f), 1.8f, 3.0f);

            // Diales en borde delantero de mesa
            radiationGeigerLed = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Geiger_LED", root, new Vector3(-0.42f, -0.49f, 1.50f), new Vector3(0.04f, 0.04f, 0.04f), CockpitMaterialPalette.MatIndicatorGreen).GetComponent<Renderer>();
            GameObject relHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Rel_Velocimeter_Housing", root, new Vector3(0.18f, -0.49f, 1.50f), new Vector3(0.14f, 0.03f, 0.14f), matConsole);
            relHousing.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            relativisticSpeedNeedle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Needle_RelSpeed", relHousing.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.09f), CockpitMaterialPalette.MatCasimirWarpCore).transform;

            GameObject gHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Antimatter_GMeter_Housing", root, new Vector3(0.42f, -0.49f, 1.50f), new Vector3(0.14f, 0.03f, 0.14f), matConsole);
            gHousing.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            gMeterNeedle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Needle_G", gHousing.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.09f), CockpitMaterialPalette.MatIndicatorRed).transform;

            // Asiento Táctico Alta-G
            GameObject seat = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Cushion", root, new Vector3(0f, -0.44f, 0.38f), new Vector3(0.58f, 0.14f, 0.60f), matAccent);
            ShipGeometryHelper.MakeClickable(seat, ShipClickAction.SeatPilot, 0, "Sentarse en Puesto Valkyrie");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Backrest", root, new Vector3(0f, -0.06f, 0.12f), new Vector3(0.52f, 0.68f, 0.14f), matAccent).transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "PilotSeat_Pedestal", root, new Vector3(0f, -0.78f, 0.38f), new Vector3(0.22f, 0.28f, 0.22f), matConsole);

            ShipGeometryHelper.CreateZoneLight(root, "Zone1_BridgeLight", new Vector3(0f, 0.88f, 1.0f), new Color(0.88f, 0.92f, 1.0f), 2.6f, 6.0f);

            // =====================================================================
            // ZONA 2: CORREDOR ESTRECHO DE BLINDAJE RADIOLÓGICO (Z = -0.35 a -5.75, Ancho ~2.05m)
            // =====================================================================
            GameObject bioFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_Floor", root, new Vector3(0f, -1.06f, -3.05f), new Vector3(2.05f, 0.14f, 5.4f), matDark);
            ShipGeometryHelper.MakeClickable(bioFloor, ShipClickAction.MoveToPoint, 1, "Caminar por Corredor Radiológico");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_FloorGratings", root, new Vector3(0f, -0.98f, -3.05f), new Vector3(0.85f, 0.02f, 5.4f), matAccent);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_Ceiling", root, new Vector3(0f, 1.24f, -3.05f), new Vector3(2.05f, 0.14f, 5.4f), matHull);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Bio_PlasmaLine_L", root, new Vector3(-0.78f, 1.02f, -3.05f), new Vector3(0.06f, 2.7f, 0.06f), matPlasma).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Bio_PlasmaLine_R", root, new Vector3(0.78f, 1.02f, -3.05f), new Vector3(0.06f, 2.7f, 0.06f), matPlasma).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_RightWall", root, new Vector3(1.04f, 0.10f, -3.05f), new Vector3(0.16f, 2.35f, 5.4f), matHull);
            // Tanque de agua delante de Z=-1.65 (libre en Z=-3.55 donde va el monitor negro)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "WaterShield_Tank_R1", root, new Vector3(0.88f, 0.08f, -1.55f), new Vector3(0.16f, 1.75f, 1.25f), CockpitMaterialPalette.MatWaterShield);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_WallScreen_Backing", root, new Vector3(0.93f, 0.25f, -3.55f), new Vector3(0.05f, 0.64f, 1.04f), matScreen);

            // Ventana ámbar izquierda
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_LeftWall_Front", root, new Vector3(-1.04f, 0.10f, -1.4f), new Vector3(0.16f, 2.35f, 2.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_LeftWall_Rear", root, new Vector3(-1.04f, 0.10f, -4.7f), new Vector3(0.16f, 2.35f, 2.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_LeftWall_Lower", root, new Vector3(-1.04f, -0.60f, -3.05f), new Vector3(0.16f, 0.90f, 1.25f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_LeftWall_Upper", root, new Vector3(-1.04f, 0.98f, -3.05f), new Vector3(0.16f, 0.58f, 1.25f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Bio_AmberViewport", root, new Vector3(-1.04f, 0.26f, -3.05f), new Vector3(0.04f, 0.80f, 1.20f), matGlass);

            ShipGeometryHelper.CreateZoneLight(root, "Zone2_BioLight", new Vector3(0f, 0.96f, -3.05f), new Color(0.82f, 0.88f, 1.0f), 2.5f, 7.5f);

            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_BioToReactor", -5.75f, 2.05f, 0.96f, -1.02f, 1.22f, 0.22f, matHull, matHazard);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_Eng", new Vector3(0f, 0.05f, -5.75f), new Vector3(0.95f, 1.85f, 0.35f), ShipClickAction.VisitZone, 2, "Ir a Reactor p-p̄");

            // =====================================================================
            // ZONA 3: CÁMARA DEL REACTOR DE ANIQUILACIÓN & ESCLUSA EVA (Z = -5.75 a -10.8)
            // =====================================================================
            GameObject reactorFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_Floor", root, new Vector3(0f, -1.06f, -8.3f), new Vector3(2.35f, 0.14f, 5.1f), matDark);
            ShipGeometryHelper.MakeClickable(reactorFloor, ShipClickAction.MoveToPoint, 2, "Caminar por Cámara del Reactor");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_Ceiling", root, new Vector3(0f, 1.26f, -8.3f), new Vector3(2.35f, 0.14f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_LeftWall", root, new Vector3(-1.16f, 0.12f, -8.3f), new Vector3(0.16f, 2.40f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_RightWall", root, new Vector3(1.16f, 0.12f, -8.3f), new Vector3(0.16f, 2.40f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_AftBulkhead", root, new Vector3(0f, 0.12f, -10.85f), new Vector3(2.35f, 2.40f, 0.20f), matHull);

            // Vasija de Confinamiento Magnético Penning HERMÉTICAMENTE SELLADA (la antimateria jamás queda expuesta)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Reactor_Pedestal", root, new Vector3(0f, -0.88f, -9.8f), new Vector3(1.35f, 0.22f, 1.35f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Penning_ArmoredVessel", root, new Vector3(0f, 0.12f, -9.8f), new Vector3(0.95f, 0.88f, 0.95f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Penning_TopCryoCap", root, new Vector3(0f, 0.98f, -9.8f), new Vector3(1.05f, 0.12f, 1.05f), matDark);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Penning_BottomCryoCap", root, new Vector3(0f, -0.72f, -9.8f), new Vector3(1.05f, 0.12f, 1.05f), matDark);
            aftReactorRings = ShipGeometryHelper.CreateTorusRing(root, "Reactor_SuperconductingRing", new Vector3(0f, 0.12f, -9.8f), 0.72f, 0.10f, 18, matDark, matAccent).transform;
            // Estrecha ranura diagnóstica blindada de estado de confinamiento (sin esfera expuesta)
            aftReactorCore = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Reactor_ShieldedTelemetrySlit", root, new Vector3(0f, 0.12f, -9.31f), new Vector3(0.18f, 0.52f, 0.04f), matPlasma).transform;
            ShipGeometryHelper.CreateZoneLight(root, "Zone3_ReactorGlow", new Vector3(0f, 0.35f, -9.1f), new Color(0.75f, 0.55f, 0.95f), 2.2f, 7.5f);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_WallScreen_Backing", root, new Vector3(-1.05f, 0.25f, -7.85f), new Vector3(0.05f, 0.64f, 1.04f), matScreen);
            ShipGeometryHelper.CreateAirlockHatch(root, "Antimatter_Airlock_Hatch", new Vector3(1.04f, -0.05f, -7.85f), Quaternion.Euler(0f, 90f, 0f), matHazard, matHull, matPlasma);
        }

        private void BuildExteriorShip(Transform extRoot)
        {
            Material matHull = CockpitMaterialPalette.MatTungstenCarbon;
            Material matDark = CockpitMaterialPalette.MatDarkMetal;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matPlasma = CockpitMaterialPalette.MatAntimatterPlasma;
            Material matRad = CockpitMaterialPalette.MatRadiatorGlow;
            Material matGlass = CockpitMaterialPalette.MatGoldAmberGlass;

            // VALKYRIE SUSPENDIDA EN ÓRBITA (sin patines de tierra; cuna de lanzamiento electromagnética en LEO)
            GameObject ship = new GameObject("AntimatterShip_3D_Valkyrie");
            ship.transform.SetParent(extRoot, false);
            ship.transform.localPosition = new Vector3(0f, 0.35f, -3.5f);

            // Escudo cónico de Berilio contra polvo ISM
            GameObject ismCone = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "ISM_Beryllium_Shield", ship.transform, new Vector3(0f, 0.25f, 8.5f), new Vector3(2.8f, 0.9f, 2.8f), matAccent);
            ismCone.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "ISM_NoseTip", ship.transform, new Vector3(0f, 0.25f, 9.4f), new Vector3(1.2f, 1.2f, 1.5f), matDark);

            // Cabina blindada estrecha de Tungsteno
            GameObject extCrew = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Ext_CrewModule", ship.transform, new Vector3(0f, 0.25f, 4.8f), new Vector3(2.0f, 1.85f, 5.2f), matHull);
            ShipGeometryHelper.MakeClickable(extCrew, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
            GameObject extCanopy = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Ext_AmberCanopy", ship.transform, new Vector3(0f, 0.72f, 7.35f), new Vector3(1.45f, 0.62f, 0.18f), matGlass);
            ShipGeometryHelper.MakeClickable(extCanopy, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");

            // Espina dorsal en celosía extralarga
            GameObject extSpine = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Valkyrie_Truss_Spine", ship.transform, new Vector3(0f, 0.25f, -2.0f), new Vector3(0.75f, 0.75f, 9.8f), matDark);
            ShipGeometryHelper.MakeClickable(extSpine, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
            for (int t = 0; t < 4; t++)
            {
                float zOff = 1.2f - t * 2.2f;
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Truss_Ring_{t}", ship.transform, new Vector3(0f, 0.25f, zOff), new Vector3(1.25f, 1.25f, 0.22f), matAccent);
            }

            // Alas Radiadoras incandescentes gigantes
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadiatorWing_L", ship.transform, new Vector3(-3.3f, 0.25f, -2.2f), new Vector3(5.0f, 0.08f, 3.4f), matRad);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadiatorWing_R", ship.transform, new Vector3(3.3f, 0.25f, -2.2f), new Vector3(5.0f, 0.08f, 3.4f), matRad);

            // Contenedores Criogénicos Penning Blindados y Herméticamente Sellados (sin esferas de plasma expuestas)
            for (int side = -1; side <= 1; side += 2)
            {
                float xPod = side * 1.35f;
                GameObject vessel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, $"PenningSealedVessel_{side}", ship.transform, new Vector3(xPod, 0.25f, -5.2f), new Vector3(1.05f, 1.45f, 1.05f), matHull);
                vessel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ShipGeometryHelper.MakeClickable(vessel, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
                // 3 collarines superconductores de confinamiento magnético externo
                for (int c = -1; c <= 1; c++)
                {
                    GameObject collar = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, $"PenningCoil_{side}_{c}", ship.transform, new Vector3(xPod, 0.25f, -5.2f + c * 0.85f), new Vector3(1.22f, 0.14f, 1.22f), matDark);
                    collar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
                // Fina banda diagnóstica blindada de estado magnético
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"PenningStatusStrip_{side}", ship.transform, new Vector3(xPod + side * 0.53f, 0.25f, -5.2f), new Vector3(0.04f, 0.12f, 1.35f), matPlasma);
            }

            // Tobera magnética de 3 anillos
            ShipGeometryHelper.CreateTorusRing(ship.transform, "MagNozzle_Ring1", new Vector3(0f, 0.25f, -6.8f), 1.95f, 0.22f, 20, matHull, matPlasma);
            ShipGeometryHelper.CreateTorusRing(ship.transform, "MagNozzle_Ring2", new Vector3(0f, 0.25f, -8.1f), 2.35f, 0.22f, 20, matHull, matPlasma);
            ShipGeometryHelper.CreateTorusRing(ship.transform, "MagNozzle_Ring3", new Vector3(0f, 0.25f, -9.4f), 2.70f, 0.22f, 20, matDark, matPlasma);

            GameObject exhaust = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Pion_Exhaust_Beam", ship.transform, new Vector3(0f, 0.25f, -10.6f), new Vector3(1.1f, 2.2f, 1.1f), matPlasma);
            exhaust.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            exteriorPionExhaust = exhaust.transform;

            // Cuna Electromagnética Orbital LEO (visible en órbita inicial antes del disparo relativista)
            orbitalLaunchCradle = new GameObject("LEO_Electromagnetic_Drydock");
            orbitalLaunchCradle.transform.SetParent(extRoot, false);
            ShipGeometryHelper.CreateTorusRing(orbitalLaunchCradle.transform, "Drydock_MagRing_F", new Vector3(0f, 0.55f, 2.5f), 4.6f, 0.22f, 24, matAccent, CockpitMaterialPalette.MatCasimirWarpCore);
            ShipGeometryHelper.CreateTorusRing(orbitalLaunchCradle.transform, "Drydock_MagRing_A", new Vector3(0f, 0.55f, -5.5f), 4.6f, 0.22f, 24, matAccent, CockpitMaterialPalette.MatCasimirWarpCore);
            GameObject evaCatwalk = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Drydock_EVA_Catwalk", orbitalLaunchCradle.transform, new Vector3(2.8f, -1.2f, 0f), new Vector3(0.85f, 0.10f, 10.5f), matDark);
            ShipGeometryHelper.MakeClickable(evaCatwalk, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
        }

        private void BuildDiegeticDisplays(Transform root)
        {
            diegeticUI = root.gameObject.AddComponent<CockpitDiegeticUI>();

            diegeticUI.InitializeScreens(
                new Color(0.82f, 0.45f, 1.0f),
                navScreenMesh, new Vector2(0.63f, 0.37f),
                new Vector3(-0.74f, -0.25f, 1.44f), Quaternion.Euler(16f, 24f, 0f), new Vector2(0.35f, 0.26f),
                new Vector3(0.74f, -0.25f, 1.44f), Quaternion.Euler(16f, -24f, 0f), new Vector2(0.35f, 0.26f),
                new Vector3(0.32f, -0.22f, 1.59f), Quaternion.Euler(15f, -5f, 0f), new Vector2(0.35f, 0.33f),
                new Vector3(0.89f, 0.25f, -3.55f), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.98f, 0.58f),
                new Vector3(-1.01f, 0.25f, -7.85f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.98f, 0.58f)
            );
        }

        public void SetExteriorViewMode(bool showExterior)
        {
            if (interiorRoot != null) interiorRoot.SetActive(!showExterior);
            if (exteriorRoot != null) exteriorRoot.SetActive(showExterior);
        }

        public void UpdateDiegeticTelemetry(in ShipTelemetrySnapshot snapshot)
        {
            if (diegeticUI != null)
            {
                diegeticUI.UpdateTelemetry(snapshot);
            }
            if (exteriorPionExhaust != null)
            {
                exteriorPionExhaust.gameObject.SetActive(snapshot.isFlying);
            }
            if (orbitalLaunchCradle != null)
            {
                orbitalLaunchCradle.SetActive(snapshot.flightProgress < 0.02f);
            }
        }

        public void UpdateTelemetryVisuals(float fuelRatio, float velocityFractionC, float feltGForce, double radiationDose_mSv, bool isWarning, bool isCritical)
        {
            fuelRatio = Mathf.Clamp01(fuelRatio);

            if (antimatterPlasmaCore != null)
            {
                float pulse = 1.0f + 0.12f * Mathf.Sin(Time.time * 6.0f);
                antimatterPlasmaCore.localScale = initialPlasmaScale * (Mathf.Max(0.2f, fuelRatio) * pulse);
            }
            if (aftReactorCore != null)
            {
                float pulse = 1.0f + 0.10f * Mathf.Sin(Time.time * 7.5f);
                aftReactorCore.localScale = new Vector3(0.18f, 0.52f * Mathf.Max(0.25f, fuelRatio) * pulse, 0.04f);
            }
            if (aftReactorRings != null && fuelRatio > 0f)
            {
                aftReactorRings.Rotate(0f, 0f, 35f * Time.deltaTime);
            }

            if (plasmaCoreLight != null)
            {
                plasmaCoreLight.intensity = fuelRatio > 0.01f ? (1.5f + velocityFractionC * 2.0f) : 0f;
            }
            if (relativisticSpeedNeedle != null)
            {
                float spdAngle = Mathf.Lerp(0f, -210f, Mathf.Clamp01(velocityFractionC / 0.60f));
                relativisticSpeedNeedle.localRotation = Quaternion.Euler(0f, spdAngle, 0f);
            }
            if (gMeterNeedle != null)
            {
                float gAngle = Mathf.Lerp(0f, -135f, Mathf.Clamp01(feltGForce / 3.5f));
                gMeterNeedle.localRotation = Quaternion.Euler(0f, gAngle, 0f);
            }
            if (magneticCoilRings != null && fuelRatio > 0f)
            {
                magneticCoilRings.Rotate(0f, 40f * Time.deltaTime, 0f);
            }
            if (radiationGeigerLed != null)
            {
                bool blink = (Mathf.Sin(Time.time * 8.0f) > 0f);
                if (isCritical || radiationDose_mSv > 1000.0)
                    radiationGeigerLed.material = blink ? CockpitMaterialPalette.MatIndicatorRed : CockpitMaterialPalette.MatConsoleDark;
                else if (isWarning || radiationDose_mSv > 250.0)
                    radiationGeigerLed.material = blink ? CockpitMaterialPalette.MatIndicatorYellow : CockpitMaterialPalette.MatIndicatorGreen;
                else
                    radiationGeigerLed.material = CockpitMaterialPalette.MatIndicatorGreen;
            }
        }
    }
}
