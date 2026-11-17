using UnityEngine;

namespace Alcubierre.Cockpit
{
    /// <summary>
    /// Modelado 3D procedural completo de la Nave Química Industrial (Cohete Vertical LOX/LH2):
    /// - Interior cilíndrico compacto multizona: Puente Cápsula, Cubierta ECLSS y Bahía de Turbobombas + Esclusa.
    /// - 4 pantallas negras diegéticas sin obstrucciones (Nav, Propelente, Casco y Sonar Táctico 2D).
    /// - Modelo exterior 3D VERTICAL sobre torre de lanzamiento en Tierra con giro gravitacional (Gravity Turn) en vuelo.
    /// </summary>
    public class ChemicalCockpit : MonoBehaviour
    {
        [Header("Referencias de Indicadores Dinámicos")]
        public Transform loxFuelLevelBar;
        public Transform lh2FuelLevelBar;
        public Transform velocimeterNeedle;
        public Transform gMeterNeedle;
        public Transform o2PressureNeedle;
        public Transform throttleLever;
        public Transform navScreenMesh;
        public Renderer[] statusLeds;

        [Header("Módulos Interior / Exterior y Pantallas Integradas")]
        public GameObject interiorRoot;
        public GameObject exteriorRoot;
        public CockpitDiegeticUI diegeticUI;

        private Vector3 initialLoxScale;
        private Vector3 initialLh2Scale;
        private Transform mainTankLoxFill;
        private Transform mainTankLh2Fill;
        private Transform exteriorExhaustGlow;
        private Transform exteriorRocketBody;
        private GameObject launchGantryObj;

        public void BuildCockpit()
        {
            gameObject.name = "Cockpit_Quimica_Vertical";
            CockpitMaterialPalette.InitializePalette();

            interiorRoot = new GameObject("Chemical_Interior_Root");
            interiorRoot.transform.SetParent(transform, false);

            exteriorRoot = new GameObject("Chemical_Exterior_Root");
            exteriorRoot.transform.SetParent(transform, false);

            BuildInteriorZones(interiorRoot.transform);
            BuildExteriorShip(exteriorRoot.transform);
            BuildDiegeticDisplays(interiorRoot.transform);

            SetExteriorViewMode(false);
        }

        private void BuildInteriorZones(Transform root)
        {
            Material matHull = CockpitMaterialPalette.MatAluminumLithium;
            Material matConsole = CockpitMaterialPalette.MatConsoleDark;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matDark = CockpitMaterialPalette.MatDarkMetal;
            Material matHazard = CockpitMaterialPalette.MatHazardAmber;
            Material matScreen = CockpitMaterialPalette.MatScreenBlack;

            // =====================================================================
            // ZONA 1: PUENTE DE CÁPSULA CILÍNDRICA COMPACTA (Ancho ~2.5m, Z = -0.35 a +2.55)
            // =====================================================================
            GameObject bridgeFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Floor", root, new Vector3(0f, -1.12f, 1.10f), new Vector3(2.5f, 0.14f, 3.0f), matAccent);
            ShipGeometryHelper.MakeClickable(bridgeFloor, ShipClickAction.MoveToPoint, 0, "Suelo Puente Química");

            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_BridgeToHab", -0.35f, 2.55f, 1.15f, -1.05f, 1.25f, 0.16f, matHull, matHazard);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_MidDeck", new Vector3(0f, 0.05f, -0.35f), new Vector3(1.1f, 1.9f, 0.35f), ShipClickAction.VisitZone, 1, "Ir a Módulo Habitacional");

            // Paredes cilíndricas compactas
            GameObject leftWall = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftWall", root, new Vector3(-1.28f, 0.15f, 1.10f), new Vector3(0.14f, 2.4f, 2.9f), matHull);
            leftWall.transform.localRotation = Quaternion.Euler(0f, 5f, -4f);
            GameObject rightWall = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightWall", root, new Vector3(1.28f, 0.15f, 1.10f), new Vector3(0.14f, 2.4f, 2.9f), matHull);
            rightWall.transform.localRotation = Quaternion.Euler(0f, -5f, 4f);

            // Nervaduras curvas del fuselaje cilíndrico
            for (int r = 0; r < 2; r++)
            {
                float rz = 0.45f + r * 1.15f;
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Rib_L_{r}", root, new Vector3(-1.20f, 0.18f, rz), new Vector3(0.10f, 2.2f, 0.12f), matAccent);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Rib_R_{r}", root, new Vector3(1.20f, 0.18f, rz), new Vector3(0.10f, 2.2f, 0.12f), matAccent);
            }

            // Techo con escotilla cenital superior
            GameObject ceiling = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Ceiling", root, new Vector3(0f, 1.28f, 1.15f), new Vector3(2.4f, 0.14f, 2.8f), matHull);
            ceiling.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Top_CrewHatch", root, new Vector3(0f, 1.19f, 1.0f), new Vector3(0.75f, 0.04f, 0.75f), matHazard);

            // Marcos del Parabrisas Frontal despejado (Y = +0.18 a +1.05 totalmente libre)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "CenterPost", root, new Vector3(0f, 0.62f, 2.48f), new Vector3(0.10f, 0.92f, 0.14f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "BottomFrame", root, new Vector3(0f, 0.12f, 2.48f), new Vector3(2.45f, 0.10f, 0.18f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "TopFrame", root, new Vector3(0f, 1.12f, 2.42f), new Vector3(2.35f, 0.14f, 0.20f), matHull);

            // Salpicadero BAJO (Y = -0.74, tope en -0.52) para que NUNCA tape ninguna pantalla
            GameObject dashBase = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Dashboard_Base", root, new Vector3(0f, -0.74f, 1.65f), new Vector3(2.35f, 0.44f, 0.95f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontLowerBulkhead", root, new Vector3(0f, -0.92f, 1.98f), new Vector3(2.45f, 0.50f, 0.16f), matHull);

            // Soporte NEGRO pantalla central Nav (izquierda-centro, sobre el salpicadero)
            GameObject navBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Bezel", root, new Vector3(-0.27f, -0.22f, 1.56f), new Vector3(0.74f, 0.44f, 0.04f), matConsole);
            navBezel.transform.localRotation = Quaternion.Euler(14f, 4f, 0f);
            GameObject navScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Display", root, new Vector3(-0.27f, -0.22f, 1.55f), new Vector3(0.70f, 0.40f, 0.02f), matScreen);
            navScreen.transform.localRotation = Quaternion.Euler(14f, 4f, 0f);
            ShipGeometryHelper.MakeClickable(navScreen, ShipClickAction.FocusConsole, 0, "Enfocar Pantalla de Navegación");
            navScreenMesh = navScreen.transform;

            // Soporte NEGRO pantalla Sonar / Mini-Mapa 2D (derecha-centro)
            GameObject radarBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Bezel", root, new Vector3(0.35f, -0.22f, 1.56f), new Vector3(0.42f, 0.40f, 0.04f), matConsole);
            radarBezel.transform.localRotation = Quaternion.Euler(14f, -6f, 0f);
            GameObject radarScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Backing", root, new Vector3(0.35f, -0.22f, 1.55f), new Vector3(0.39f, 0.37f, 0.02f), matScreen);
            radarScreen.transform.localRotation = Quaternion.Euler(14f, -6f, 0f);
            ShipGeometryHelper.MakeClickable(radarScreen, ShipClickAction.FocusConsole, 0, "Enfocar Sonar 2D");

            // Soporte NEGRO consola lateral izquierda y derecha (completamente visibles sobre la mesa)
            GameObject leftScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftConsole_Backing", root, new Vector3(-0.84f, -0.25f, 1.40f), new Vector3(0.42f, 0.30f, 0.03f), matScreen);
            leftScreen.transform.localRotation = Quaternion.Euler(16f, 24f, 0f);
            GameObject rightScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightConsole_Backing", root, new Vector3(0.84f, -0.25f, 1.40f), new Vector3(0.42f, 0.30f, 0.03f), matScreen);
            rightScreen.transform.localRotation = Quaternion.Euler(16f, -24f, 0f);

            // Tanques Criogénicos indicadores en esquinas del puente
            GameObject lh2Housing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Tank_LH2_Housing", root, new Vector3(-1.08f, -0.45f, 1.52f), new Vector3(0.16f, 0.28f, 0.16f), matAccent);
            GameObject lh2Liquid = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Tank_LH2_LiquidLevel", lh2Housing.transform, Vector3.zero, new Vector3(0.85f, 0.85f, 0.85f), CockpitMaterialPalette.MatLH2Fuel);
            lh2FuelLevelBar = lh2Liquid.transform;
            initialLh2Scale = lh2FuelLevelBar.localScale;

            GameObject loxHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Tank_LOX_Housing", root, new Vector3(1.08f, -0.45f, 1.52f), new Vector3(0.16f, 0.28f, 0.16f), matAccent);
            GameObject loxLiquid = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Tank_LOX_LiquidLevel", loxHousing.transform, Vector3.zero, new Vector3(0.85f, 0.85f, 0.85f), CockpitMaterialPalette.MatLOXFuel);
            loxFuelLevelBar = loxLiquid.transform;
            initialLoxScale = loxFuelLevelBar.localScale;

            // Diales analógicos pequeños en el borde superior del tablero
            GameObject spdHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Velocimeter_Housing", root, new Vector3(-0.48f, -0.49f, 1.44f), new Vector3(0.14f, 0.03f, 0.14f), matConsole);
            spdHousing.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            velocimeterNeedle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Needle_Speed", spdHousing.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.09f), CockpitMaterialPalette.MatIndicatorYellow).transform;

            GameObject gMeterHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "GMeter_Housing", root, new Vector3(-0.24f, -0.49f, 1.44f), new Vector3(0.14f, 0.03f, 0.14f), matConsole);
            gMeterHousing.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            gMeterNeedle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Needle_G", gMeterHousing.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.09f), CockpitMaterialPalette.MatIndicatorRed).transform;

            GameObject o2Housing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "O2_Pressure_Housing", root, new Vector3(0.24f, -0.49f, 1.44f), new Vector3(0.14f, 0.03f, 0.14f), matConsole);
            o2Housing.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            o2PressureNeedle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Needle_O2", o2Housing.transform, new Vector3(0f, 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.09f), CockpitMaterialPalette.MatIndicatorGreen).transform;

            // Palanca de empuje + LEDs
            GameObject throttlePedestal = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Throttle_Pedestal", root, new Vector3(0.04f, -0.52f, 1.32f), new Vector3(0.14f, 0.16f, 0.24f), matConsole);
            throttleLever = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Throttle_Lever", throttlePedestal.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.035f, 0.14f, 0.035f), CockpitMaterialPalette.MatIndicatorYellow).transform;

            statusLeds = new Renderer[3];
            statusLeds[0] = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "LED_Nominal", root, new Vector3(0.45f, -0.49f, 1.44f), new Vector3(0.03f, 0.03f, 0.03f), CockpitMaterialPalette.MatIndicatorGreen).GetComponent<Renderer>();
            statusLeds[1] = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "LED_Warning", root, new Vector3(0.51f, -0.49f, 1.44f), new Vector3(0.03f, 0.03f, 0.03f), CockpitMaterialPalette.MatIndicatorYellow).GetComponent<Renderer>();
            statusLeds[2] = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "LED_Critical", root, new Vector3(0.57f, -0.49f, 1.44f), new Vector3(0.03f, 0.03f, 0.03f), CockpitMaterialPalette.MatIndicatorRed).GetComponent<Renderer>();

            // Asiento de piloto reclinado para lanzamiento vertical
            GameObject seat = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Cushion", root, new Vector3(0f, -0.45f, 0.38f), new Vector3(0.62f, 0.14f, 0.62f), matAccent);
            ShipGeometryHelper.MakeClickable(seat, ShipClickAction.SeatPilot, 0, "Sentarse en Puesto de Piloto");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Backrest", root, new Vector3(0f, -0.08f, 0.12f), new Vector3(0.56f, 0.68f, 0.14f), matAccent).transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "PilotSeat_Pedestal", root, new Vector3(0f, -0.80f, 0.38f), new Vector3(0.22f, 0.30f, 0.22f), matConsole);

            ShipGeometryHelper.CreateZoneLight(root, "Zone1_BridgeLight", new Vector3(0f, 0.88f, 1.0f), new Color(1.0f, 0.96f, 0.90f), 2.5f, 6.0f);

            // =====================================================================
            // ZONA 2: MÓDULO HABITACIONAL ECLSS (Z = -0.35 a -5.75)
            // =====================================================================
            GameObject habFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_Floor", root, new Vector3(0f, -1.12f, -3.05f), new Vector3(2.5f, 0.14f, 5.4f), matDark);
            ShipGeometryHelper.MakeClickable(habFloor, ShipClickAction.MoveToPoint, 1, "Caminar por Módulo Habitacional");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_FloorPath", root, new Vector3(0f, -1.03f, -3.05f), new Vector3(0.95f, 0.02f, 5.4f), matAccent);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_Ceiling", root, new Vector3(0f, 1.28f, -3.05f), new Vector3(2.5f, 0.14f, 5.4f), matHull);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_RightWall", root, new Vector3(1.24f, 0.12f, -3.05f), new Vector3(0.14f, 2.45f, 5.4f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_LeftWall_Front", root, new Vector3(-1.24f, 0.12f, -1.4f), new Vector3(0.14f, 2.45f, 2.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_LeftWall_Rear", root, new Vector3(-1.24f, 0.12f, -4.7f), new Vector3(0.14f, 2.45f, 2.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_LeftWall_Lower", root, new Vector3(-1.24f, -0.60f, -3.05f), new Vector3(0.14f, 0.92f, 1.25f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_LeftWall_Upper", root, new Vector3(-1.24f, 1.00f, -3.05f), new Vector3(0.14f, 0.62f, 1.25f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_PortholeGlass", root, new Vector3(-1.24f, 0.28f, -3.05f), new Vector3(0.03f, 0.85f, 1.2f), CockpitMaterialPalette.MatReinforcedGlass);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "CrewBunk_Base", root, new Vector3(-0.92f, -0.45f, -1.75f), new Vector3(0.52f, 0.12f, 1.75f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "ECLSS_Console", root, new Vector3(0.95f, -0.42f, -1.75f), new Vector3(0.45f, 1.05f, 1.45f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "ECLSS_O2_Tank1", root, new Vector3(0.96f, 0.30f, -1.40f), new Vector3(0.20f, 0.42f, 0.20f), CockpitMaterialPalette.MatIndicatorGreen);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "ECLSS_O2_Tank2", root, new Vector3(0.96f, 0.30f, -2.05f), new Vector3(0.20f, 0.42f, 0.20f), CockpitMaterialPalette.MatLOXFuel);

            // Monitor Negro de Zona 2 en pared derecha despejada (Z = -3.65, bien separado del tanque ECLSS)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Hab_WallScreen_Backing", root, new Vector3(1.13f, 0.25f, -3.65f), new Vector3(0.05f, 0.64f, 1.04f), matScreen);
            ShipGeometryHelper.CreateZoneLight(root, "Zone2_HabLight", new Vector3(0f, 1.00f, -3.05f), new Color(1.0f, 0.96f, 0.90f), 2.4f, 7.5f);

            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_HabToEng", -5.75f, 2.55f, 1.15f, -1.05f, 1.25f, 0.16f, matHull, matHazard);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_Eng", new Vector3(0f, 0.05f, -5.75f), new Vector3(1.1f, 1.9f, 0.35f), ShipClickAction.VisitZone, 2, "Ir a Sala de Turbobombas");

            // =====================================================================
            // ZONA 3: BAHÍA DE TURBOBOMBAS LOX/LH2 & ESCLUSA (Z = -5.75 a -10.8)
            // =====================================================================
            GameObject engFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_Floor", root, new Vector3(0f, -1.12f, -8.3f), new Vector3(2.5f, 0.14f, 5.1f), matDark);
            ShipGeometryHelper.MakeClickable(engFloor, ShipClickAction.MoveToPoint, 2, "Caminar por Sala de Motores");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_Ceiling", root, new Vector3(0f, 1.28f, -8.3f), new Vector3(2.5f, 0.14f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_LeftWall", root, new Vector3(-1.24f, 0.12f, -8.3f), new Vector3(0.14f, 2.45f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_RightWall", root, new Vector3(1.24f, 0.12f, -8.3f), new Vector3(0.14f, 2.45f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_AftBulkhead", root, new Vector3(0f, 0.12f, -10.85f), new Vector3(2.5f, 2.45f, 0.18f), matHull);

            GameObject bigLh2 = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "MainTank_LH2", root, new Vector3(-0.62f, -0.05f, -9.85f), new Vector3(0.82f, 0.90f, 0.82f), matAccent);
            mainTankLh2Fill = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "MainTank_LH2_Core", bigLh2.transform, Vector3.zero, new Vector3(0.86f, 0.85f, 0.86f), CockpitMaterialPalette.MatLH2Fuel).transform;

            GameObject bigLox = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "MainTank_LOX", root, new Vector3(0.62f, -0.05f, -9.85f), new Vector3(0.82f, 0.90f, 0.82f), matAccent);
            mainTankLoxFill = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "MainTank_LOX_Core", bigLox.transform, Vector3.zero, new Vector3(0.86f, 0.85f, 0.86f), CockpitMaterialPalette.MatLOXFuel).transform;

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Turbopump_Manifold", root, new Vector3(0f, -0.45f, -9.85f), new Vector3(0.38f, 0.48f, 0.38f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_WallScreen_Backing", root, new Vector3(-1.13f, 0.25f, -7.85f), new Vector3(0.05f, 0.64f, 1.04f), matScreen);
            ShipGeometryHelper.CreateAirlockHatch(root, "Chemical_Airlock_Hatch", new Vector3(1.12f, -0.05f, -7.85f), Quaternion.Euler(0f, 90f, 0f), matHazard, matConsole, CockpitMaterialPalette.MatIndicatorGreen);

            ShipGeometryHelper.CreateZoneLight(root, "Zone3_EngLight", new Vector3(0f, 1.00f, -8.3f), new Color(0.85f, 0.92f, 1.0f), 2.5f, 7.5f);
        }

        private void BuildExteriorShip(Transform extRoot)
        {
            Material matHull = CockpitMaterialPalette.MatAluminumLithium;
            Material matDark = CockpitMaterialPalette.MatDarkMetal;
            Material matTiles = CockpitMaterialPalette.MatHeatshieldBlack;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matGlass = CockpitMaterialPalette.MatReinforcedGlass;
            Material matGlow = CockpitMaterialPalette.MatThrusterGlow;
            Material matGantry = CockpitMaterialPalette.MatLaunchGantry;
            Material matHazard = CockpitMaterialPalette.MatHazardAmber;

            // COHETE VERTICAL MULTI-ETAPA (Posición de pie sobre plataforma en Tierra Y = -1.60f)
            GameObject rocket = new GameObject("ChemicalShip_3D_VerticalRocket");
            rocket.transform.SetParent(extRoot, false);
            rocket.transform.localPosition = new Vector3(0f, 5.2f, 0f);
            exteriorRocketBody = rocket.transform;

            // Tanque principal inferior (Etapa Criogénica LOX/LH2 naranja-aluminio vertical)
            GameObject stage1Tank = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Stage1_CoreTank", rocket.transform, new Vector3(0f, -2.1f, 0f), new Vector3(2.9f, 3.6f, 2.9f), matHazard);
            ShipGeometryHelper.MakeClickable(stage1Tank, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Interstage_Skirt", rocket.transform, new Vector3(0f, 1.8f, 0f), new Vector3(2.92f, 0.85f, 2.92f), matTiles);

            // Módulo Tripulado Superior (Al-Li 2195 Plateado) + Cúpula de Cabina apuntando hacia arriba (+Y)
            GameObject crewHull = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "UpperStage_CrewHull", rocket.transform, new Vector3(0f, 4.1f, 0f), new Vector3(2.75f, 1.9f, 2.75f), matHull);
            ShipGeometryHelper.MakeClickable(crewHull, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "UpperStage_NoseCap", rocket.transform, new Vector3(0f, 6.1f, 0f), new Vector3(2.65f, 2.2f, 2.65f), matHull);
            GameObject extCanopy = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Ext_CockpitCanopy", rocket.transform, new Vector3(0f, 5.65f, 1.15f), new Vector3(1.1f, 0.55f, 0.25f), matGlass);
            extCanopy.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            ShipGeometryHelper.MakeClickable(extCanopy, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");

            // 4 Aletas aerodinámicas verticales en la base
            for (int f = 0; f < 4; f++)
            {
                float ang = f * 90f;
                Vector3 pos = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, -4.6f, 1.75f);
                GameObject fin = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"BaseFin_{f}", rocket.transform, pos, new Vector3(0.14f, 2.2f, 1.15f), matDark);
                fin.transform.localRotation = Quaternion.Euler(0f, ang, 0f);
            }

            // 3 Toberas RS-25 en la base del cohete apuntando hacia abajo (-Y)
            Vector3[] nozzleOffsets = { new Vector3(0f, -6.0f, 0.52f), new Vector3(-0.55f, -6.0f, -0.35f), new Vector3(0.55f, -6.0f, -0.35f) };
            for (int i = 0; i < nozzleOffsets.Length; i++)
            {
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, $"Engine_Bell_{i}", rocket.transform, nozzleOffsets[i], new Vector3(0.72f, 0.65f, 0.72f), matDark);
                GameObject glow = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, $"Engine_Glow_{i}", rocket.transform, nozzleOffsets[i] + new Vector3(0f, -0.85f, 0f), new Vector3(0.62f, 0.60f, 0.62f), matGlow);
                if (i == 0) exteriorExhaustGlow = glow.transform;
            }

            // 4 Patas de soporte en la base tocando suelo Y = -1.60 global (-6.80 local)
            Vector3[] legCoords = { new Vector3(-1.8f, -5.85f, 1.8f), new Vector3(1.8f, -5.85f, 1.8f), new Vector3(-1.8f, -5.85f, -1.8f), new Vector3(1.8f, -5.85f, -1.8f) };
            for (int i = 0; i < legCoords.Length; i++)
            {
                GameObject strut = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"LandingStrut_{i}", rocket.transform, legCoords[i], new Vector3(0.18f, 1.8f, 0.18f), matAccent);
                strut.transform.localRotation = Quaternion.Euler(Mathf.Sign(legCoords[i].z) * -18f, 0f, Mathf.Sign(legCoords[i].x) * 18f);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, $"LandingPad_{i}", rocket.transform, new Vector3(legCoords[i].x * 1.15f, -6.72f, legCoords[i].z * 1.15f), new Vector3(0.60f, 0.10f, 0.60f), matDark);
            }

            // Torre de Lanzamiento Vertical / Umbilical Gantry en Tierra (junto al cohete)
            launchGantryObj = new GameObject("Earth_Launch_Gantry_Tower");
            launchGantryObj.transform.SetParent(extRoot, false);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Gantry_TowerColumn", launchGantryObj.transform, new Vector3(4.2f, 5.2f, 0f), new Vector3(1.6f, 13.5f, 1.6f), matGantry);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Gantry_CrewBridgeArm", launchGantryObj.transform, new Vector3(2.35f, 9.2f, 0f), new Vector3(3.1f, 0.35f, 0.95f), matAccent);
            GameObject rampBase = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Gantry_ElevatorAccess", launchGantryObj.transform, new Vector3(3.1f, -0.95f, 1.5f), new Vector3(2.2f, 0.14f, 1.2f), matHazard);
            ShipGeometryHelper.MakeClickable(rampBase, ShipClickAction.ToggleDisembark, 0, "Subir a la Torre y Nave");
        }

        private void BuildDiegeticDisplays(Transform root)
        {
            diegeticUI = root.gameObject.AddComponent<CockpitDiegeticUI>();

            diegeticUI.InitializeScreens(
                new Color(0.25f, 0.90f, 1.0f),
                navScreenMesh, new Vector2(0.68f, 0.38f),
                new Vector3(-0.84f, -0.25f, 1.38f), Quaternion.Euler(16f, 24f, 0f), new Vector2(0.40f, 0.28f),
                new Vector3(0.84f, -0.25f, 1.38f), Quaternion.Euler(16f, -24f, 0f), new Vector2(0.40f, 0.28f),
                new Vector3(0.35f, -0.22f, 1.53f), Quaternion.Euler(14f, -6f, 0f), new Vector2(0.37f, 0.35f),
                new Vector3(1.09f, 0.25f, -3.65f), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.98f, 0.58f),
                new Vector3(-1.09f, 0.25f, -7.85f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.98f, 0.58f)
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
            if (exteriorExhaustGlow != null)
            {
                exteriorExhaustGlow.gameObject.SetActive(snapshot.isFlying);
            }
            if (launchGantryObj != null)
            {
                launchGantryObj.SetActive(snapshot.flightProgress < 0.02f);
            }
            if (exteriorRocketBody != null)
            {
                // Giro Gravitacional: Vertical (0° pitch) en plataforma -> inclinándose a horizontal (+84° en X) en crucero -> vertical al aterrizar
                float targetPitchX = 0f;
                if (snapshot.flightProgress >= 0.02f && snapshot.flightProgress < 0.16f)
                {
                    targetPitchX = Mathf.Lerp(0f, 84f, (snapshot.flightProgress - 0.02f) / 0.14f);
                }
                else if (snapshot.flightProgress >= 0.16f && snapshot.flightProgress < 0.94f)
                {
                    targetPitchX = 84f;
                }
                else if (snapshot.flightProgress >= 0.94f)
                {
                    targetPitchX = Mathf.Lerp(84f, 0f, (snapshot.flightProgress - 0.94f) / 0.06f);
                }
                exteriorRocketBody.localRotation = Quaternion.Euler(targetPitchX, 0f, 0f);
            }
        }

        public void UpdateTelemetryVisuals(float fuelRatio, float currentVelocityKms, float feltGForce, bool isWarning, bool isCritical)
        {
            fuelRatio = Mathf.Clamp01(fuelRatio);
            if (loxFuelLevelBar != null)
                loxFuelLevelBar.localScale = new Vector3(initialLoxScale.x, initialLoxScale.y * fuelRatio, initialLoxScale.z);
            if (lh2FuelLevelBar != null)
                lh2FuelLevelBar.localScale = new Vector3(initialLh2Scale.x, initialLh2Scale.y * fuelRatio, initialLh2Scale.z);
            if (mainTankLoxFill != null)
                mainTankLoxFill.localScale = new Vector3(0.86f, Mathf.Max(0.05f, 0.85f * fuelRatio), 0.86f);
            if (mainTankLh2Fill != null)
                mainTankLh2Fill.localScale = new Vector3(0.86f, Mathf.Max(0.05f, 0.85f * fuelRatio), 0.86f);

            if (velocimeterNeedle != null)
            {
                float speedFraction = Mathf.Clamp01(currentVelocityKms / 18.0f);
                velocimeterNeedle.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-120f, 120f, speedFraction), 0f);
            }

            if (gMeterNeedle != null)
            {
                float gFraction = Mathf.Clamp01(feltGForce / 6.0f);
                gMeterNeedle.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-110f, 110f, gFraction), 0f);
            }

            if (throttleLever != null)
            {
                float leverAngle = feltGForce > 0.1f ? -25f : 15f;
                throttleLever.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
            }

            if (statusLeds != null && statusLeds.Length >= 3)
            {
                statusLeds[0].enabled = !isWarning && !isCritical;
                statusLeds[1].enabled = isWarning && !isCritical;
                statusLeds[2].enabled = isCritical && (Mathf.Sin(Time.time * 12f) > 0f);
            }
        }
    }
}
