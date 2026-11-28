using UnityEngine;

namespace Alcubierre.Cockpit
{
    /// <summary>
    /// Modelado 3D procedural completo de la Nave de Curvatura Alcubierre (IXS Enterprise):
    /// - Arquitectura ESPACIOSA Y PANORÁMICA (~4.6m de ancho x 2.7m de altura):
    ///   Puente Panorámico Cero-G circular, Amplio Observatorio Cuántico y Gran Salón de Anillos Casimir + Esclusa EVA.
    /// - 4 pantallas negras diegéticas sin obstrucciones (Nav, Resonador Casimir, Supervivencia y Sonar Táctico 2D).
    /// - Modelo exterior 3D completo SUSPENDIDO EN ÓRBITA ESPACIAL (sin patas terrestres ni aterrizaje en suelo).
    /// </summary>
    public class WarpCockpit : MonoBehaviour
    {
        [Header("Referencias de Indicadores Dinámicos")]
        public Transform casimirResonatorCore;
        public Light warpCoreLight;
        public Transform metricHoloProjector;
        public Transform navScreenMesh;
        public Transform gZeroDialMesh;

        [Header("Módulos Interior / Exterior y Pantallas Integradas")]
        public GameObject interiorRoot;
        public GameObject exteriorRoot;
        public CockpitDiegeticUI diegeticUI;

        private Vector3 initialResonatorScale;
        private Transform obsHoloBubble;
        private Transform aftCasimirRingInner;
        private Transform aftCasimirRingOuter;
        private Transform aftCasimirSphere;
        private Transform exteriorForwardRing;
        private Transform exteriorAftRing;

        public void BuildCockpit()
        {
            gameObject.name = "Cockpit_Alcubierre_IXS_Enterprise";
            CockpitMaterialPalette.InitializePalette();

            interiorRoot = new GameObject("Warp_Interior_Root");
            interiorRoot.transform.SetParent(transform, false);

            exteriorRoot = new GameObject("Warp_Exterior_Root");
            exteriorRoot.transform.SetParent(transform, false);

            BuildInteriorZones(interiorRoot.transform);
            BuildExteriorShip(exteriorRoot.transform);
            BuildDiegeticDisplays(interiorRoot.transform);

            SetExteriorViewMode(false);
        }

        private void BuildInteriorZones(Transform root)
        {
            Material matHull = CockpitMaterialPalette.MatPearlTitanium;
            Material matConsole = CockpitMaterialPalette.MatConsoleDark;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matGlass = CockpitMaterialPalette.MatPanoramicGlass;
            Material matWarpCore = CockpitMaterialPalette.MatCasimirWarpCore;
            Material matScreen = CockpitMaterialPalette.MatScreenBlack;

            // =====================================================================
            // ZONA 1: PUENTE PANORÁMICO ESPACIOSO CERO-G (Ancho ~4.6m, Z = -0.35 a +2.90)
            // =====================================================================
            GameObject bridgeFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Floor_Platform", root, new Vector3(0f, -1.10f, 1.35f), new Vector3(4.6f, 0.12f, 3.8f), matHull);
            ShipGeometryHelper.MakeClickable(bridgeFloor, ShipClickAction.MoveToPoint, 0, "Caminar por Puente Panorámico");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Floor_QuantumResonanceRing", root, new Vector3(0f, -1.03f, 1.35f), new Vector3(3.8f, 0.02f, 3.2f), matWarpCore);

            // Gran mamparo abierto (portal amplio 2.1m) hacia Observatorio Cuántico
            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_BridgeToObs", -0.35f, 4.6f, 2.0f, -1.05f, 1.62f, 0.16f, matHull, matWarpCore);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_MidDeck", new Vector3(0f, 0.15f, -0.35f), new Vector3(1.9f, 2.1f, 0.35f), ShipClickAction.VisitZone, 1, "Ir a Observatorio Cuántico");

            // Pilares espaciados a 2.25m para sensación de amplitud total
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftArchPillar", root, new Vector3(-2.25f, 0.35f, 1.35f), new Vector3(0.18f, 2.75f, 3.2f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightArchPillar", root, new Vector3(2.25f, 0.35f, 1.35f), new Vector3(0.18f, 2.75f, 3.2f), matHull);

            GameObject roof = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Roof_Dome", root, new Vector3(0f, 1.65f, 1.35f), new Vector3(4.5f, 0.10f, 3.8f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Roof_QuantumHalo", root, new Vector3(0f, 1.58f, 1.35f), new Vector3(3.0f, 0.02f, 2.6f), matWarpCore);

            // Ventanal Panorámico Gigante totalmente abierto (sin poste central bloqueando vista)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Canopy_BaseRing", root, new Vector3(0f, -0.45f, 2.65f), new Vector3(4.2f, 0.10f, 1.4f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Canopy_TopRing", root, new Vector3(0f, 1.42f, 2.50f), new Vector3(4.1f, 0.10f, 1.3f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Canopy_Rib_Left", root, new Vector3(-1.45f, 0.50f, 2.65f), new Vector3(0.08f, 1.8f, 0.10f), matHull).transform.localRotation = Quaternion.Euler(-12f, 18f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Canopy_Rib_Right", root, new Vector3(1.45f, 0.50f, 2.65f), new Vector3(0.08f, 1.8f, 0.10f), matHull).transform.localRotation = Quaternion.Euler(-12f, -18f, 0f);

            // Consola Flotante BAJA de Timón (Y = -0.74 -> tope en -0.52) con 4 Pantallas Negras flotantes claras
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FloatingConsole_Base", root, new Vector3(0f, -0.74f, 1.68f), new Vector3(2.8f, 0.42f, 0.90f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "FrontLowerBulkhead", root, new Vector3(0f, -0.92f, 2.15f), new Vector3(4.2f, 0.45f, 0.14f), matHull);

            GameObject navBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Bezel", root, new Vector3(-0.30f, -0.22f, 1.60f), new Vector3(0.80f, 0.46f, 0.04f), matConsole);
            navBezel.transform.localRotation = Quaternion.Euler(14f, 4f, 0f);
            GameObject navScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "NavScreen_Display", root, new Vector3(-0.30f, -0.22f, 1.59f), new Vector3(0.76f, 0.43f, 0.02f), matScreen);
            navScreen.transform.localRotation = Quaternion.Euler(14f, 4f, 0f);
            ShipGeometryHelper.MakeClickable(navScreen, ShipClickAction.FocusConsole, 0, "Enfocar Navegación Alcubierre");
            navScreenMesh = navScreen.transform;

            GameObject radarBezel = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Bezel", root, new Vector3(0.36f, -0.22f, 1.60f), new Vector3(0.44f, 0.42f, 0.04f), matConsole);
            radarBezel.transform.localRotation = Quaternion.Euler(14f, -6f, 0f);
            GameObject radarScreen = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RadarScreen_Backing", root, new Vector3(0.36f, -0.22f, 1.59f), new Vector3(0.41f, 0.39f, 0.02f), matScreen);
            radarScreen.transform.localRotation = Quaternion.Euler(14f, -6f, 0f);
            ShipGeometryHelper.MakeClickable(radarScreen, ShipClickAction.FocusConsole, 0, "Enfocar Sonar 2D");

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "LeftConsole_Backing", root, new Vector3(-1.02f, -0.24f, 1.42f), new Vector3(0.48f, 0.34f, 0.03f), matScreen).transform.localRotation = Quaternion.Euler(15f, 22f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "RightConsole_Backing", root, new Vector3(1.02f, -0.24f, 1.42f), new Vector3(0.48f, 0.34f, 0.03f), matScreen).transform.localRotation = Quaternion.Euler(15f, -22f, 0f);

            // Resonador Casimir decorativo en ala izquierda espaciosa
            GameObject coreStand = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "CasimirStand", root, new Vector3(-1.62f, -0.72f, 1.45f), new Vector3(0.42f, 0.25f, 0.42f), matConsole);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "ResonatorRing_Outer", coreStand.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.85f, 0.08f, 0.85f), matHull);
            GameObject coreSphere = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Casimir_Energy_Core", coreStand.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.40f, 0.40f, 0.40f), matWarpCore);
            casimirResonatorCore = coreSphere.transform;
            initialResonatorScale = casimirResonatorCore.localScale;
            warpCoreLight = ShipGeometryHelper.CreateZoneLight(coreSphere.transform, "WarpCore_PointLight", Vector3.zero, new Color(0.15f, 0.85f, 1.0f), 2.2f, 4.0f);

            // Mini Holograma de Burbuja Métrica sobre mesa derecha
            GameObject holoBase = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "HoloProjector_Base", root, new Vector3(1.55f, -0.52f, 1.45f), new Vector3(0.24f, 0.06f, 0.24f), matConsole);
            metricHoloProjector = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Holo_Metric_Bubble", holoBase.transform, new Vector3(0f, 1.6f, 0f), new Vector3(0.26f, 0.16f, 0.26f), matWarpCore).transform;

            GameObject gZeroDisplay = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "GZero_Dial", root, new Vector3(0.70f, -0.49f, 1.44f), new Vector3(0.16f, 0.10f, 0.04f), matConsole);
            gZeroDialMesh = gZeroDisplay.transform;
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Geodesic_Confirmation_LED", gZeroDisplay.transform, new Vector3(0f, 0f, -0.03f), new Vector3(0.05f, 0.05f, 0.05f), CockpitMaterialPalette.MatIndicatorGreen);

            // Sillón de Mando Comandante
            GameObject seat = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Cushion", root, new Vector3(0f, -0.44f, 0.38f), new Vector3(0.68f, 0.14f, 0.66f), matHull);
            ShipGeometryHelper.MakeClickable(seat, ShipClickAction.SeatPilot, 0, "Sentarse en Puente IXS");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "PilotSeat_Backrest", root, new Vector3(0f, -0.06f, 0.12f), new Vector3(0.60f, 0.72f, 0.14f), matHull).transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "PilotSeat_Pedestal", root, new Vector3(0f, -0.78f, 0.38f), new Vector3(0.26f, 0.30f, 0.26f), matConsole);

            ShipGeometryHelper.CreateZoneLight(root, "Zone1_BridgeLight", new Vector3(0f, 1.25f, 1.1f), new Color(0.92f, 0.96f, 1.0f), 3.0f, 8.0f);

            // =====================================================================
            // ZONA 2: AMPLIO OBSERVATORIO CUÁNTICO (Ancho ~4.6m, Z = -0.35 a -5.75)
            // =====================================================================
            GameObject obsFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_Floor", root, new Vector3(0f, -1.10f, -3.05f), new Vector3(4.6f, 0.14f, 5.4f), matHull);
            ShipGeometryHelper.MakeClickable(obsFloor, ShipClickAction.MoveToPoint, 1, "Caminar por Observatorio Cuántico");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_FloorLightStrip_L", root, new Vector3(-0.95f, -1.02f, -3.05f), new Vector3(0.05f, 0.02f, 5.3f), matWarpCore);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_FloorLightStrip_R", root, new Vector3(0.95f, -1.02f, -3.05f), new Vector3(0.05f, 0.02f, 5.3f), matWarpCore);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_Ceiling", root, new Vector3(0f, 1.62f, -3.05f), new Vector3(4.6f, 0.14f, 5.4f), matHull);

            // Grandes Ventanales Panorámicos Laterales (X = ±2.25)
            for (int side = -1; side <= 1; side += 2)
            {
                float xPos = side * 2.25f;
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Obs_WallFront_{side}", root, new Vector3(xPos, 0.25f, -1.00f), new Vector3(0.14f, 2.75f, 1.3f), matHull);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Obs_WallRear_{side}", root, new Vector3(xPos, 0.25f, -5.10f), new Vector3(0.14f, 2.75f, 1.3f), matHull);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Obs_WallLower_{side}", root, new Vector3(xPos, -0.62f, -3.05f), new Vector3(0.14f, 0.90f, 2.8f), matHull);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Obs_WallUpper_{side}", root, new Vector3(xPos, 1.32f, -3.05f), new Vector3(0.14f, 0.60f, 2.8f), matHull);
                ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Obs_Glass_{side}", root, new Vector3(xPos, 0.38f, -3.05f), new Vector3(0.03f, 1.25f, 2.75f), matGlass);
            }

            // Mesa Holográfica amplia + Sofás de Observación + Monitor Negro Zona 2 en pared derecha trasera
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Obs_HoloTable", root, new Vector3(-1.25f, -0.55f, -2.75f), new Vector3(1.10f, 0.45f, 1.10f), matConsole);
            obsHoloBubble = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "Obs_HoloMetricSphere", root, new Vector3(-1.25f, 0.18f, -2.75f), new Vector3(0.75f, 0.44f, 0.75f), matWarpCore).transform;

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_LoungeBench", root, new Vector3(-1.55f, -0.72f, -4.45f), new Vector3(0.80f, 0.36f, 1.55f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Obs_WallScreen_Backing", root, new Vector3(2.12f, 0.28f, -4.95f), new Vector3(0.05f, 0.72f, 1.16f), matScreen);

            ShipGeometryHelper.CreateZoneLight(root, "Zone2_ObsLight", new Vector3(0f, 1.28f, -3.05f), new Color(0.85f, 0.96f, 1.0f), 2.8f, 9.0f);

            ShipGeometryHelper.CreateArchBulkhead(root, "Bulkhead_ObsToCasimir", -5.75f, 4.6f, 2.0f, -1.05f, 1.62f, 0.16f, matHull, matWarpCore);
            ShipGeometryHelper.CreateClickablePortal(root, "Portal_To_Eng", new Vector3(0f, 0.15f, -5.75f), new Vector3(1.9f, 2.1f, 0.35f), ShipClickAction.VisitZone, 2, "Ir a Anillos Casimir");

            // =====================================================================
            // ZONA 3: GRAN SALÓN DE ANILLOS CASIMIR & ESCLUSA EVA (Ancho ~4.6m)
            // =====================================================================
            GameObject coreFloor = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Core_Floor", root, new Vector3(0f, -1.10f, -8.3f), new Vector3(4.6f, 0.14f, 5.1f), matHull);
            ShipGeometryHelper.MakeClickable(coreFloor, ShipClickAction.MoveToPoint, 2, "Caminar por Cámara Casimir");
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Core_Ceiling", root, new Vector3(0f, 1.62f, -8.3f), new Vector3(4.6f, 0.14f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Core_LeftWall", root, new Vector3(-2.25f, 0.25f, -8.3f), new Vector3(0.16f, 2.75f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Core_RightWall", root, new Vector3(2.25f, 0.25f, -8.3f), new Vector3(0.16f, 2.75f, 5.1f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Core_AftBulkhead", root, new Vector3(0f, 0.25f, -10.85f), new Vector3(4.6f, 2.75f, 0.20f), matHull);

            // Gran Generador Coaxial Doble Toroidal Casimir con Cavidad de Vacío Herméticamente Sellada
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Core_BasePedestal", root, new Vector3(0f, -0.92f, -9.85f), new Vector3(2.1f, 0.22f, 2.1f), matConsole);
            aftCasimirRingOuter = ShipGeometryHelper.CreateTorusRing(root, "Casimir_Toroid_Outer", new Vector3(0f, 0.25f, -9.85f), 1.30f, 0.14f, 22, matHull, matWarpCore).transform;
            aftCasimirRingInner = ShipGeometryHelper.CreateTorusRing(root, "Casimir_Toroid_Inner", new Vector3(0f, 0.25f, -9.85f), 0.92f, 0.10f, 18, matAccent, matConsole).transform;
            // Carcasa blindada de metamaterial Casimir + ranura óptica de fase (sin esfera suelta expuesta)
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Casimir_SealedMetamaterialCore", root, new Vector3(0f, 0.25f, -9.85f), new Vector3(0.85f, 0.85f, 0.85f), matConsole);
            aftCasimirSphere = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "Casimir_PhaseWaveguideBand", root, new Vector3(0f, 0.25f, -9.85f), new Vector3(0.88f, 0.14f, 0.88f), matWarpCore).transform;

            ShipGeometryHelper.CreateZoneLight(root, "Zone3_CasimirLight", new Vector3(0f, 0.55f, -9.0f), new Color(0.18f, 0.88f, 1.0f), 3.2f, 9.5f);

            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "Eng_WallScreen_Backing", root, new Vector3(-2.12f, 0.28f, -7.85f), new Vector3(0.05f, 0.72f, 1.16f), matScreen);
            ShipGeometryHelper.CreateAirlockHatch(root, "Warp_Airlock_Hatch", new Vector3(2.10f, -0.05f, -7.85f), Quaternion.Euler(0f, 90f, 0f), matWarpCore, matHull, CockpitMaterialPalette.MatIndicatorGreen);
        }

        private void BuildExteriorShip(Transform extRoot)
        {
            Material matHull = CockpitMaterialPalette.MatPearlTitanium;
            Material matConsole = CockpitMaterialPalette.MatConsoleDark;
            Material matAccent = CockpitMaterialPalette.MatInteriorAccent;
            Material matGlass = CockpitMaterialPalette.MatPanoramicGlass;
            Material matWarpCore = CockpitMaterialPalette.MatCasimirWarpCore;

            // IXS ENTERPRISE SUSPENDIDA EN ÓRBITA PROFUNDA (Sin patas terrestres ni suelo)
            GameObject ship = new GameObject("WarpShip_3D_IXSEnterprise");
            ship.transform.SetParent(extRoot, false);
            ship.transform.localPosition = new Vector3(0f, 0.45f, -3.2f);

            // Fuselaje central blanco perla futurista ancho (~22m longitud)
            GameObject fuselage = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Capsule, "IXS_CentralFuselage", ship.transform, new Vector3(0f, 0.2f, 0.5f), new Vector3(3.6f, 7.6f, 2.8f), matHull);
            fuselage.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ShipGeometryHelper.MakeClickable(fuselage, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");

            // Amplia Cúpula Panorámica del Puente
            GameObject extCanopy = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Sphere, "IXS_BridgeCanopyDome", ship.transform, new Vector3(0f, 1.05f, 5.8f), new Vector3(2.9f, 1.35f, 2.8f), matGlass);
            ShipGeometryHelper.MakeClickable(extCanopy, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");

            // Aleta dorsal de sensores y quilla gravítica ventral
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "IXS_DorsalSpine", ship.transform, new Vector3(0f, 1.65f, -0.5f), new Vector3(0.36f, 1.25f, 8.2f), matHull);
            ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "IXS_VentralKeel", ship.transform, new Vector3(0f, -1.15f, 0f), new Vector3(1.25f, 0.45f, 9.0f), matConsole);

            // Los dos monumentales anillos toroidales coaxiales Alcubierre-White suspendidos
            for (int r = 0; r < 2; r++)
            {
                float zRing = (r == 0) ? 2.4f : -3.2f;
                float radius = (r == 0) ? 4.8f : 5.2f;
                for (int p = 0; p < 3; p++)
                {
                    float a = (p * 120f + 90f) * Mathf.Deg2Rad;
                    Vector3 pylonPos = new Vector3(Mathf.Cos(a) * (radius * 0.5f), Mathf.Sin(a) * (radius * 0.5f) + 0.2f, zRing);
                    GameObject pylon = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, $"Pylon_{r}_{p}", ship.transform, pylonPos, new Vector3(0.28f, radius * 0.85f, 0.60f), matAccent);
                    pylon.transform.localRotation = Quaternion.Euler(0f, 0f, (a * Mathf.Rad2Deg) - 90f);
                }

                GameObject ring = ShipGeometryHelper.CreateTorusRing(ship.transform, $"Alcubierre_WarpRing_{r}", new Vector3(0f, 0.2f, zRing), radius, 0.50f, 30, matHull, matWarpCore);
                if (r == 0) exteriorForwardRing = ring.transform;
                else exteriorAftRing = ring.transform;
            }

            // Carcasa Trasera Sellada de Condensadores Casimir + Guía de Onda Métrica + Esclusa EVA Orbital
            GameObject aftHousing = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cylinder, "IXS_AftCasimirHousing", ship.transform, new Vector3(0f, 0.2f, -6.9f), new Vector3(2.1f, 1.35f, 2.1f), matConsole);
            aftHousing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ShipGeometryHelper.MakeClickable(aftHousing, ShipClickAction.ToggleDisembark, 0, "Subir a la Nave");
            ShipGeometryHelper.CreateTorusRing(ship.transform, "IXS_AftFluxCollar", new Vector3(0f, 0.2f, -7.85f), 1.15f, 0.14f, 20, matAccent, matWarpCore);
            GameObject evaHandle = ShipGeometryHelper.CreatePrimitive(PrimitiveType.Cube, "IXS_Orbital_EVA_AirlockDock", ship.transform, new Vector3(2.25f, 0.1f, -4.6f), new Vector3(0.75f, 0.95f, 1.4f), matAccent);
            ShipGeometryHelper.MakeClickable(evaHandle, ShipClickAction.ToggleDisembark, 0, "Entrar por Esclusa Orbital");
        }

        private void BuildDiegeticDisplays(Transform root)
        {
            diegeticUI = root.gameObject.AddComponent<CockpitDiegeticUI>();

            diegeticUI.InitializeScreens(
                new Color(0.15f, 0.92f, 1.0f),
                navScreenMesh, new Vector2(0.74f, 0.42f),
                new Vector3(-1.02f, -0.24f, 1.40f), Quaternion.Euler(15f, 22f, 0f), new Vector2(0.46f, 0.32f),
                new Vector3(1.02f, -0.24f, 1.40f), Quaternion.Euler(15f, -22f, 0f), new Vector2(0.46f, 0.32f),
                new Vector3(0.36f, -0.22f, 1.57f), Quaternion.Euler(14f, -6f, 0f), new Vector2(0.39f, 0.37f),
                new Vector3(2.08f, 0.28f, -4.95f), Quaternion.Euler(0f, 90f, 0f), new Vector2(1.10f, 0.68f),
                new Vector3(-2.08f, 0.28f, -7.85f), Quaternion.Euler(0f, -90f, 0f), new Vector2(1.10f, 0.68f)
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
        }

        public void UpdateTelemetryVisuals(float warpFactor, bool isWarpActive, bool isWarning = false, bool isCritical = false)
        {
            if (casimirResonatorCore != null)
            {
                float freq = isWarpActive ? Mathf.Max(6f, warpFactor * 0.8f) : 2.5f;
                if (isCritical) freq = 24.0f;
                float pulse = 1.0f + 0.15f * Mathf.Sin(Time.time * freq);
                casimirResonatorCore.localScale = initialResonatorScale * pulse;
            }

            if (warpCoreLight != null)
            {
                if (isCritical)
                {
                    bool blink = Mathf.Sin(Time.time * 12f) > 0f;
                    warpCoreLight.color = blink ? Color.red : new Color(0.15f, 0.85f, 1.0f);
                    warpCoreLight.intensity = blink ? 3.5f : 0.8f;
                }
                else
                {
                    warpCoreLight.color = new Color(0.15f, 0.85f, 1.0f);
                    warpCoreLight.intensity = isWarpActive ? (2.2f + Mathf.PingPong(Time.time * 4f, 1.2f)) : 1.2f;
                }
            }

            if (metricHoloProjector != null)
            {
                float rotSpeed = isCritical ? 180f : 30f;
                metricHoloProjector.Rotate(0f, rotSpeed * Time.deltaTime, 0f);
                float deformPulse = 1.0f + 0.10f * Mathf.Sin(Time.time * 5f);
                metricHoloProjector.localScale = new Vector3(0.24f * deformPulse, 0.14f, 0.24f * (2f - deformPulse));
            }

            if (obsHoloBubble != null)
            {
                obsHoloBubble.Rotate(0f, 24f * Time.deltaTime, 0f);
                float p = 1.0f + 0.08f * Mathf.Sin(Time.time * 4f);
                obsHoloBubble.localScale = new Vector3(0.75f * p, 0.44f, 0.75f * (2f - p));
            }

            float ringSpeed = isWarpActive ? 65f : 12f;
            if (aftCasimirRingOuter != null) aftCasimirRingOuter.Rotate(0f, 0f, ringSpeed * Time.deltaTime);
            if (aftCasimirRingInner != null) aftCasimirRingInner.Rotate(0f, 0f, -ringSpeed * 1.4f * Time.deltaTime);
            if (aftCasimirSphere != null)
            {
                float sPulse = 1.0f + 0.08f * Mathf.Sin(Time.time * (isWarpActive ? 10f : 3f));
                aftCasimirSphere.localScale = new Vector3(0.88f, 0.14f * sPulse, 0.88f);
            }

            if (exteriorForwardRing != null && isWarpActive) exteriorForwardRing.Rotate(0f, 0f, 18f * Time.deltaTime);
            if (exteriorAftRing != null && isWarpActive) exteriorAftRing.Rotate(0f, 0f, -18f * Time.deltaTime);
        }
    }
}
