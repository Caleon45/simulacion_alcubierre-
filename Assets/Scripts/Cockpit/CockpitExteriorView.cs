using UnityEngine;
using Alcubierre;

namespace Alcubierre.Cockpit
{
    /// <summary>
    /// Gestiona la visualización del entorno exterior visible desde el parabrisas de las cabinas 3D:
    /// 1. Secuencia realista de despegue y transición atmosférica:
    ///    - En superficie: Cielo azul diurno Rayleigh con nubes y horizonte terrestre visible.
    ///    - Ascenso transónico/supersónico: Condensación y estelas de nubes pasando por la ventana.
    ///    - Estratosfera y Mesosfera: Azul celeste -> Cobalto profundo -> Índigo Kármán (100 km) -> Negro cósmico absoluto.
    /// 2. Horizonte terrestre curvo que se aleja conforme la nave gana altitud orbital.
    /// 3. Campo estelar permanente de alta fidelidad (450 estrellas) con polvo cósmico luminoso sin colapso recursivo.
    /// 4. Facsímil planetario continuo que crece desde disco distante hasta orbe planetario iluminado por el Sol.
    /// 5. Efectos relativistas de haz frontal (Headlight Beaming), corrimiento Doppler y halo toroidal Warp Casimir.
    /// </summary>
    public class CockpitExteriorView : MonoBehaviour
    {
        [Header("Referencias")]
        public Transform cockpitRoot;
        public Camera povCamera;

        [Header("Sol Exterior y Luz Celestial")]
        public Light ambientSunLight;
        public GameObject sunDiskObj;

        [Header("Horizonte Terrestre (Despegue y Ascenso)")]
        public GameObject earthHorizonObj;
        public MeshRenderer earthHorizonRenderer;

        [Header("Plataforma / Terreno Planetario (Desembarco)")]
        public GameObject landingGroundObj;
        public MeshRenderer landingGroundRenderer;
        public Material landingGroundMaterial;
        private bool isDisembarked = false;
        private bool canLandOnCurrentTarget = true;

        [Header("Facsímil Planetario de Destino")]
        public GameObject proximityPlanetObj;
        public MeshRenderer planetRenderer;
        public Material planetMaterial;
        private GameObject proximitySaturnRingObj;
        private GameObject proximityBlackHoleObj;
        private ParticleSystem skyDomeStarsPS;
        private GameObject[] terrainFeatureObjs;

        [Header("Halo Toroidal Warp & Lente Gravitacional (Alcubierre)")]
        public GameObject warpTorusHaloObj;
        public MeshRenderer warpHaloRenderer;
        private Transform warpLensRingInner;
        private Transform warpLensRingOuter;
        private Transform warpMetricWaveRing;

        // Partículas del campo estelar y polvo cósmico
        private ParticleSystem starFieldPS;
        private ParticleSystem.Particle[] stars;
        private Vector3[] starBaseCoords;       // Coordenadas base inmutables (evita colapso a 0,0)
        private float[] starZDepths;            // Profundidad z individual
        private Color[] starBaseColors;         // Colores espectrales astronómicos (O, B, A, G, M)
        private const int MaxStars = 450;

        // Polvo cósmico interestelar
        private ParticleSystem cosmicDustPS;
        private const int MaxDust = 120;

        // Nubes atmosféricas de baja cota durante el ascenso
        private ParticleSystem cloudWispsPS;

        // Estado físico del vuelo en tiempo real
        private bool isFlying = false;
        private float flightProgress = 0f;
        private double currentVelocityKms = 0.0;
        private double velocityFractionC = 0.0;
        private double feltGForce = 0.0;
        private PropulsionMode activeMode = PropulsionMode.Chemical;
        private Color currentTargetColor = Color.white;
        private string currentTargetName = "";
        private float courseYawOffsetDeg = 0f;
        private float coursePitchOffsetDeg = 0f;
        private bool isShieldActive = false;
        private double simElapsedTimeEarthSec = 0.0;
        private double distanceCoveredKm = 0.0;
        private double distanceToSunAU = 1.0;
        private float baseCameraFov = 60f;

        // Shaking
        public Vector3 CurrentShakeOffset { get; private set; } = Vector3.zero;
        private float shakeIntensity = 0f;

        public void Initialize(Transform rootTransform, Camera cameraRef)
        {
            cockpitRoot = rootTransform;
            povCamera = cameraRef;

            BuildAtmosphereAndLight();
            BuildEarthHorizon();
            BuildLandingGround();
            BuildPanoramicSkyDomeStars();
            BuildStarfield();
            BuildCosmicDust();
            BuildAtmosphericClouds();
            BuildWarpTorusHalo();
            BuildProximityPlanet();
        }

        private void BuildPanoramicSkyDomeStars()
        {
            // Cúpula celeste 360° con 1,800 estrellas policromáticas y banda de la Vía Láctea
            // para que el espacio exterior sea vivo y luminoso en cualquier dirección (dentro y fuera de la nave)
            GameObject domeObj = new GameObject("Panoramic360_SkyDomeStars");
            domeObj.transform.SetParent(transform, false);
            domeObj.transform.localPosition = Vector3.zero;

            skyDomeStarsPS = domeObj.AddComponent<ParticleSystem>();
            var main = skyDomeStarsPS.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 1800;
            main.startLifetime = Mathf.Infinity;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = skyDomeStarsPS.emission;
            emission.enabled = false;

            var rend = domeObj.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(sh);
            Texture2D tex = CreateSoftGlowTexture(32);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            rend.material = mat;

            var pts = new ParticleSystem.Particle[1800];
            System.Random rng = new System.Random(1337);
            for (int i = 0; i < pts.Length; i++)
            {
                // 35% concentradas en una banda galáctica inclinada (Vía Láctea), 65% isotrópicas en toda la esfera 360°
                double u = rng.NextDouble() * 2.0 - 1.0;
                double theta = rng.NextDouble() * System.Math.PI * 2.0;
                if (i < 630)
                {
                    u *= 0.22; // Banda galáctica
                }
                double s = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - u * u));
                Vector3 dir = new Vector3((float)(s * System.Math.Cos(theta)), (float)u, (float)(s * System.Math.Sin(theta)));
                if (i < 630) dir = Quaternion.Euler(28f, 15f, -35f) * dir;

                float radius = 880f + (float)rng.NextDouble() * 140f;
                pts[i].position = dir * radius;
                pts[i].startSize = 2.2f + (float)(rng.NextDouble() * rng.NextDouble()) * 6.5f;
                pts[i].remainingLifetime = 1e6f;
                pts[i].startLifetime = 1e6f;

                double tint = rng.NextDouble();
                Color c = tint < 0.58 ? new Color(0.96f, 0.98f, 1.0f, 0.92f)
                        : (tint < 0.78 ? new Color(0.68f, 0.85f, 1.0f, 0.88f)
                        : (tint < 0.92 ? new Color(1.0f, 0.90f, 0.68f, 0.85f)
                        : new Color(1.0f, 0.62f, 0.45f, 0.82f)));
                pts[i].startColor = c;
            }
            skyDomeStarsPS.SetParticles(pts, pts.Length);
        }

        private void BuildAtmosphereAndLight()
        {
            // Luz solar direccional suave que entra oblicua por el parabrisas
            GameObject sunLightObj = new GameObject("Cockpit_ExternalSunLight");
            sunLightObj.transform.SetParent(transform, false);
            sunLightObj.transform.localPosition = new Vector3(8f, 10f, 6f);
            sunLightObj.transform.localRotation = Quaternion.Euler(38f, -28f, 0f);

            ambientSunLight = sunLightObj.AddComponent<Light>();
            ambientSunLight.type = LightType.Directional;
            ambientSunLight.color = new Color(1f, 0.98f, 0.93f);
            ambientSunLight.intensity = 1.35f;

            // Disco solar de alta resolución visible en el firmamento distante
            sunDiskObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sunDiskObj.name = "Celestial_SunDisk";
            sunDiskObj.transform.SetParent(transform, false);
            sunDiskObj.transform.localPosition = new Vector3(18f, 14f, 42f);
            sunDiskObj.transform.localScale = Vector3.one * 3.2f;
            sunDiskObj.GetComponent<MeshFilter>().sharedMesh = ShipGeometryHelper.CreateHighResSphereMesh(48, 32);

            Collider col = sunDiskObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            MeshRenderer sunRen = sunDiskObj.GetComponent<MeshRenderer>();
            sunRen.material = CelestialBody.CreatePlanetShaderMaterial("Sol", new Color(1f, 0.92f, 0.45f));
        }

        private void BuildEarthHorizon()
        {
            // Orbe gigante curvo de alta resolución colocado debajo del morro
            earthHorizonObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            earthHorizonObj.name = "Earth_LimbHorizon";
            earthHorizonObj.transform.SetParent(transform, false);
            earthHorizonObj.transform.localPosition = new Vector3(0f, -110f, 22f);
            earthHorizonObj.transform.localScale = new Vector3(180f, 180f, 180f);
            earthHorizonObj.GetComponent<MeshFilter>().sharedMesh = ShipGeometryHelper.CreateHighResSphereMesh(64, 40);

            Collider col = earthHorizonObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            earthHorizonRenderer = earthHorizonObj.GetComponent<MeshRenderer>();
            earthHorizonRenderer.material = CelestialBody.CreatePlanetShaderMaterial("Tierra", new Color(0.18f, 0.42f, 0.75f));
        }

        private void BuildLandingGround()
        {
            landingGroundObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            landingGroundObj.name = "Planetary_LandingGround";
            landingGroundObj.transform.SetParent(transform, false);
            landingGroundObj.transform.localPosition = new Vector3(0f, -1.72f, -2.0f);
            landingGroundObj.transform.localScale = new Vector3(68f, 0.20f, 68f);

            ShipGeometryHelper.MakeClickable(landingGroundObj, ShipClickAction.MoveToPoint, 3, "Caminar por Superficie");

            landingGroundRenderer = landingGroundObj.GetComponent<MeshRenderer>();
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            landingGroundMaterial = new Material(litShader);
            landingGroundMaterial.color = new Color(0.26f, 0.30f, 0.34f);
            if (landingGroundMaterial.HasProperty("_BaseColor")) landingGroundMaterial.SetColor("_BaseColor", new Color(0.26f, 0.30f, 0.34f));
            if (landingGroundMaterial.HasProperty("_Smoothness")) landingGroundMaterial.SetFloat("_Smoothness", 0.18f);
            landingGroundRenderer.material = landingGroundMaterial;

            // Anillo de plataforma de aterrizaje alrededor de la nave
            GameObject padRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            padRing.name = "LandingPad_Deck";
            padRing.transform.SetParent(landingGroundObj.transform, false);
            padRing.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            padRing.transform.localScale = new Vector3(0.32f, 0.25f, 0.32f);
            ShipGeometryHelper.MakeClickable(padRing, ShipClickAction.MoveToPoint, 3, "Caminar por Plataforma");
            padRing.GetComponent<MeshRenderer>().material = CockpitMaterialPalette.MatGroundPad;

            // Relieve planetario procedural alrededor de la plataforma (cráteres lunares, colinas marcianas, rocas)
            terrainFeatureObjs = new GameObject[12];
            for (int i = 0; i < terrainFeatureObjs.Length; i++)
            {
                float ang = (i / (float)terrainFeatureObjs.Length) * Mathf.PI * 2f + 0.25f;
                float dist = 0.34f + (i % 3) * 0.06f; // En coordenadas locales del cilindro (radio = 0.5)
                GameObject hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                hill.name = $"Terrain_Ridge_{i}";
                hill.transform.SetParent(landingGroundObj.transform, false);
                hill.transform.localPosition = new Vector3(Mathf.Cos(ang) * dist, 0.4f, Mathf.Sin(ang) * dist);
                float sx = 0.09f + (i % 4) * 0.025f;
                float sy = 4.5f + (i % 3) * 3.2f; // Compensa escala Y = 0.20 del padre
                hill.transform.localScale = new Vector3(sx, sy, sx * 1.15f);
                Destroy(hill.GetComponent<Collider>());
                hill.GetComponent<MeshRenderer>().material = landingGroundMaterial;
                terrainFeatureObjs[i] = hill;
            }

            landingGroundObj.SetActive(false);
        }

        private void BuildStarfield()
        {
            GameObject psObj = new GameObject("Cockpit_StarfieldSystem");
            psObj.transform.SetParent(transform, false);
            psObj.transform.localPosition = Vector3.zero;

            starFieldPS = psObj.AddComponent<ParticleSystem>();
            var main = starFieldPS.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = MaxStars;
            main.startLifetime = 10000f;
            main.startSpeed = 0f;
            main.startSize = 0.22f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = starFieldPS.emission;
            emission.rateOverTime = 0f;

            var shape = starFieldPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 26f, 50f);

            var rend = psObj.GetComponent<ParticleSystemRenderer>();
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                                   Shader.Find("Particles/Standard Unlit") ??
                                   Shader.Find("Mobile/Particles/Additive") ??
                                   Shader.Find("Sprites/Default");
            Material starMat = new Material(particleShader);
            Texture2D glowTex = CreateSoftGlowTexture(32);
            starMat.mainTexture = glowTex;
            if (starMat.HasProperty("_BaseMap")) starMat.SetTexture("_BaseMap", glowTex);
            rend.material = starMat;

            // Arrays de estrellas con coordenadas base inmutables para evitar cualquier colapso numérico
            stars = new ParticleSystem.Particle[MaxStars];
            starBaseCoords = new Vector3[MaxStars];
            starZDepths = new float[MaxStars];
            starBaseColors = new Color[MaxStars];

            // Paleta espectral estelar: Blanco azulado (O/B), Blanco (A), Amarillo solar (G) y Ámbar/Rojo (K/M)
            Color[] spectralTints = new Color[]
            {
                new Color(0.85f, 0.95f, 1.0f, 1.0f),  // Blanco azulado (Clase B/A)
                new Color(1.0f, 1.0f, 1.0f, 1.0f),    // Blanco puro
                new Color(1.0f, 0.96f, 0.88f, 1.0f),  // Blanco cálido / Solar (Clase G)
                new Color(1.0f, 0.85f, 0.65f, 1.0f),  // Naranja suave (Clase K)
                new Color(0.65f, 0.88f, 1.0f, 1.0f)   // Azul brillante
            };

            for (int i = 0; i < MaxStars; i++)
            {
                starBaseCoords[i] = new Vector3(
                    Random.Range(-20f, 20f),
                    Random.Range(-13f, 13f),
                    0f
                );
                starZDepths[i] = Random.Range(4.5f, 54f);
                starBaseColors[i] = spectralTints[Random.Range(0, spectralTints.Length)];

                stars[i].position = new Vector3(starBaseCoords[i].x, starBaseCoords[i].y, starZDepths[i]);
                stars[i].startSize = Random.Range(0.16f, 0.34f);
                stars[i].startColor = starBaseColors[i];
                stars[i].remainingLifetime = 10000f;
            }

            starFieldPS.SetParticles(stars, MaxStars);
        }

        private void BuildCosmicDust()
        {
            GameObject dustObj = new GameObject("Cockpit_CosmicDustSystem");
            dustObj.transform.SetParent(transform, false);
            dustObj.transform.localPosition = Vector3.zero;

            cosmicDustPS = dustObj.AddComponent<ParticleSystem>();
            var main = cosmicDustPS.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = MaxDust;
            main.startLifetime = 3.5f;
            main.startSpeed = 8.0f;
            main.startSize = 0.045f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = cosmicDustPS.emission;
            emission.rateOverTime = 30f;

            var shape = cosmicDustPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0f, 18f);
            shape.scale = new Vector3(16f, 10f, 2f);
            shape.rotation = new Vector3(0f, 180f, 0f); // Se mueven hacia la cabina

            var rend = dustObj.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                           Shader.Find("Particles/Standard Unlit") ??
                           Shader.Find("Sprites/Default");
            Material dustMat = new Material(shader);
            dustMat.color = new Color(0.9f, 0.95f, 1f, 0.75f);
            rend.material = dustMat;

            cosmicDustPS.gameObject.SetActive(false);
        }

        private void BuildAtmosphericClouds()
        {
            GameObject cloudObj = new GameObject("Cockpit_AtmosphericVaporSystem");
            cloudObj.transform.SetParent(transform, false);
            cloudObj.transform.localPosition = new Vector3(0f, 0f, 4.5f);

            cloudWispsPS = cloudObj.AddComponent<ParticleSystem>();
            var main = cloudWispsPS.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 60;
            main.startLifetime = 1.4f;
            main.startSpeed = 16.0f;
            main.startSize = 1.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = cloudWispsPS.emission;
            emission.rateOverTime = 22f;

            var shape = cloudWispsPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 4f, 0f);
            shape.scale = new Vector3(12f, 1f, 8f);
            shape.rotation = new Vector3(90f, 0f, 0f); // Estelas bajando verticalmente en el ascenso

            var rend = cloudObj.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                           Shader.Find("Particles/Standard Unlit") ??
                           Shader.Find("Sprites/Default");
            Material cloudMat = new Material(shader);
            cloudMat.color = new Color(1f, 1f, 1f, 0.35f);
            Texture2D tex = CreateSoftGlowTexture(64);
            cloudMat.mainTexture = tex;
            rend.material = cloudMat;

            cloudWispsPS.gameObject.SetActive(false);
        }

        private void BuildWarpTorusHalo()
        {
            // Campo de distorsión métrica de Alcubierre (anillos de lente gravitacional + onda de contracción frontal)
            warpTorusHaloObj = new GameObject("Warp_GravitationalLens_Field");
            warpTorusHaloObj.transform.SetParent(transform, false);
            warpTorusHaloObj.transform.localPosition = new Vector3(0f, 0.30f, 8.5f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");

            Material innerLensMat = new Material(unlit);
            innerLensMat.color = new Color(0.32f, 0.96f, 1.0f, 0.85f);
            Material outerLensMat = new Material(unlit);
            outerLensMat.color = new Color(0.55f, 0.25f, 1.0f, 0.65f);
            Material waveMat = new Material(unlit);
            waveMat.color = new Color(0.15f, 0.78f, 1.0f, 0.55f);

            GameObject innerRing = ShipGeometryHelper.CreateTorusRing(warpTorusHaloObj.transform, "Warp_EinsteinRing_Inner", new Vector3(0f, 0f, 0f), 3.65f, 0.08f, 36, innerLensMat, innerLensMat);
            GameObject outerRing = ShipGeometryHelper.CreateTorusRing(warpTorusHaloObj.transform, "Warp_ExpansionShell_Outer", new Vector3(0f, 0f, 1.8f), 5.35f, 0.11f, 36, outerLensMat, outerLensMat);
            GameObject metricWave = ShipGeometryHelper.CreateTorusRing(warpTorusHaloObj.transform, "Warp_ContractionWave_Front", new Vector3(0f, 0f, 4.5f), 2.8f, 0.06f, 32, waveMat, waveMat);

            warpLensRingInner = innerRing.transform;
            warpLensRingOuter = outerRing.transform;
            warpMetricWaveRing = metricWave.transform;
            warpHaloRenderer = innerRing.GetComponentInChildren<MeshRenderer>();

            warpTorusHaloObj.SetActive(false);
        }

        private void BuildProximityPlanet()
        {
            proximityPlanetObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            proximityPlanetObj.name = "ProximityPlanet_Facsimile";
            proximityPlanetObj.transform.SetParent(transform, false);
            proximityPlanetObj.transform.localPosition = new Vector3(0f, 0.35f, 200f);
            proximityPlanetObj.transform.localScale = Vector3.zero;
            // Malla UV de alta resolución (64x40) para curvas planetarias suaves sin facetas al acercarse
            proximityPlanetObj.GetComponent<MeshFilter>().sharedMesh = ShipGeometryHelper.CreateHighResSphereMesh(64, 40);

            Destroy(proximityPlanetObj.GetComponent<Collider>());

            planetRenderer = proximityPlanetObj.GetComponent<MeshRenderer>();
            planetMaterial = CelestialBody.CreatePlanetShaderMaterial("Luna", new Color(0.85f, 0.85f, 0.88f));
            planetRenderer.material = planetMaterial;

            // Anillos de Saturno compuestos por 900 puntitos/asteroides de hielo y roca orbitando (con División de Cassini)
            proximitySaturnRingObj = new GameObject("Proximity_SaturnAsteroidRings");
            proximitySaturnRingObj.transform.SetParent(proximityPlanetObj.transform, false);
            proximitySaturnRingObj.transform.localPosition = Vector3.zero;
            proximitySaturnRingObj.transform.localRotation = Quaternion.Euler(18f, 0f, 14f);

            ParticleSystem satPS = proximitySaturnRingObj.AddComponent<ParticleSystem>();
            var smain = satPS.main;
            smain.loop = false;
            smain.playOnAwake = false;
            smain.maxParticles = 950;
            smain.startLifetime = Mathf.Infinity;
            smain.startSpeed = 0f;
            smain.simulationSpace = ParticleSystemSimulationSpace.Local;
            smain.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var sem = satPS.emission;
            sem.enabled = false;

            var srend = proximitySaturnRingObj.GetComponent<ParticleSystemRenderer>();
            Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material sMat = new Material(pSh);
            Texture2D sTex = CreateSoftGlowTexture(16);
            sMat.mainTexture = sTex;
            if (sMat.HasProperty("_BaseMap")) sMat.SetTexture("_BaseMap", sTex);
            srend.material = sMat;

            var ringPts = new ParticleSystem.Particle[950];
            System.Random rng = new System.Random(777);
            for (int i = 0; i < ringPts.Length; i++)
            {
                float ang = (float)(rng.NextDouble() * System.Math.PI * 2.0);
                // Radio en unidades locales de la esfera (radio planeta = 0.5): anillo B (0.68..0.92), División de Cassini (0.92..0.98), anillo A (0.98..1.20)
                float rad = (i < 550)
                    ? (0.68f + (float)rng.NextDouble() * 0.24f)
                    : (0.98f + (float)rng.NextDouble() * 0.22f);
                float yOff = ((float)rng.NextDouble() - 0.5f) * 0.015f;
                ringPts[i].position = new Vector3(Mathf.Cos(ang) * rad, yOff, Mathf.Sin(ang) * rad);
                ringPts[i].startSize = 0.012f + (float)rng.NextDouble() * 0.022f;
                ringPts[i].remainingLifetime = 1e6f;
                ringPts[i].startLifetime = 1e6f;
                float ice = (float)rng.NextDouble();
                ringPts[i].startColor = Color.Lerp(new Color(0.88f, 0.80f, 0.62f, 0.92f), new Color(0.96f, 0.95f, 0.90f, 0.85f), ice);
            }
            satPS.SetParticles(ringPts, ringPts.Length);
            proximitySaturnRingObj.SetActive(false);

            // Agujero Negro Relativista (Schwarzschild: sombra b_crit + anillo de fotones + disco de acreción + lente gravitacional)
            proximityBlackHoleObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            proximityBlackHoleObj.name = "Proximity_RelativisticBlackHole";
            proximityBlackHoleObj.transform.SetParent(proximityPlanetObj.transform, false);
            proximityBlackHoleObj.transform.localPosition = Vector3.zero;
            proximityBlackHoleObj.transform.localScale = Vector3.one * 2.15f;
            Destroy(proximityBlackHoleObj.GetComponent<Collider>());
            Shader bhShader = Shader.Find("Alcubierre/BlackHoleAccretion");
            if (bhShader != null)
            {
                proximityBlackHoleObj.GetComponent<MeshRenderer>().material = new Material(bhShader);
            }
            proximityBlackHoleObj.SetActive(false);

            proximityPlanetObj.SetActive(false);
        }

        public void SetTargetDestination(string name, Color color, bool canLand = true)
        {
            currentTargetName = name;
            currentTargetColor = color;
            canLandOnCurrentTarget = canLand;

            bool isBlackHole = name.Contains("Sagitario") || name.Contains("Agujero") || name.Contains("Cygnus");
            if (planetRenderer != null)
            {
                planetMaterial = CelestialBody.CreatePlanetShaderMaterial(name, color);
                planetRenderer.material = planetMaterial;
                planetRenderer.enabled = !isBlackHole;
            }
            if (proximitySaturnRingObj != null)
            {
                proximitySaturnRingObj.SetActive(name.Contains("Saturno"));
            }
            if (proximityBlackHoleObj != null)
            {
                proximityBlackHoleObj.SetActive(isBlackHole);
            }
        }

        public void UpdateFlightTelemetry(bool flying, float progress, double vFractionC, double gForce, PropulsionMode mode, float yawDevDeg = 0f, float pitchDevDeg = 0f, double velocityKms = 0.0, bool shieldActive = false, double elapsedEarthSec = 0.0, double distCoveredKm = 0.0, double distSunAU = 1.0)
        {
            isFlying = flying;
            flightProgress = progress;
            velocityFractionC = vFractionC;
            currentVelocityKms = velocityKms;
            feltGForce = gForce;
            activeMode = mode;
            courseYawOffsetDeg = yawDevDeg;
            coursePitchOffsetDeg = pitchDevDeg;
            isShieldActive = shieldActive;
            simElapsedTimeEarthSec = elapsedEarthSec;
            distanceCoveredKm = distCoveredKm;
            distanceToSunAU = System.Math.Max(0.25, distSunAU);
        }

        public void SetBaseCameraFov(float fov)
        {
            baseCameraFov = fov;
        }

        public void SetDisembarkedState(bool disembarked)
        {
            isDisembarked = disembarked;
        }

        public bool IsOnSolidGround()
        {
            // Despegue desde Tierra: sólo Química parte del suelo; Antimateria y Alcubierre parten desde órbita.
            if (flightProgress < 0.01f) return activeMode == PropulsionMode.Chemical;
            // Aterrizaje en destino: las 3 naves pueden aterrizar en cuerpos rocosos/terrestres (Luna, Marte, Venus, Ceres);
            // en gigantes gaseosos (Júpiter, Saturno, Urano, Neptuno) y estrellas siempre se orbita.
            if (flightProgress >= 0.985f && canLandOnCurrentTarget) return true;
            return false;
        }

        private void Update()
        {
            UpdateSkyColorAndAtmosphere();
            UpdateEarthHorizon();
            UpdateLandingGround();
            UpdateStarfieldOptics();
            UpdateCosmicDust();
            UpdateWarpHaloVisual();
            UpdateProximityPlanetFacsimile();
            UpdateCockpitShake();
        }

        private void UpdateLandingGround()
        {
            if (landingGroundObj == null) return;
            bool isLandingPhase = (canLandOnCurrentTarget && flightProgress >= 0.955f);
            bool showGround = (isDisembarked && IsOnSolidGround()) || isLandingPhase;
            if (landingGroundObj.activeSelf != showGround)
            {
                landingGroundObj.SetActive(showGround);
            }
            if (showGround)
            {
                if (isDisembarked)
                {
                    landingGroundObj.transform.localPosition = new Vector3(0f, -1.72f, -2.0f);
                }
                else
                {
                    float tLand = Mathf.InverseLerp(0.955f, 1.0f, flightProgress);
                    float yGround = Mathf.Lerp(-16.5f, -1.72f, Mathf.Pow(tLand, 0.7f));
                    landingGroundObj.transform.localPosition = new Vector3(0f, yGround, -2.0f);
                }

                if (landingGroundMaterial != null)
                {
                    Color gColor;
                    if (flightProgress < 0.01f)
                    {
                        gColor = new Color(0.24f, 0.34f, 0.26f); // Plataforma y suelo terrestre
                    }
                    else if (currentTargetName.Contains("Luna") || currentTargetName.Contains("Mercurio"))
                    {
                        gColor = new Color(0.45f, 0.45f, 0.48f); // Regolito lunar gris
                    }
                    else if (currentTargetName.Contains("Marte"))
                    {
                        gColor = new Color(0.62f, 0.28f, 0.16f); // Óxido marciano
                    }
                    else
                    {
                        gColor = Color.Lerp(currentTargetColor, new Color(0.35f, 0.35f, 0.38f), 0.35f);
                    }
                    landingGroundMaterial.color = gColor;
                    if (landingGroundMaterial.HasProperty("_BaseColor")) landingGroundMaterial.SetColor("_BaseColor", gColor);
                }
            }
        }

        /// <summary>
        /// Transición fotométricamente coherente del cielo diurno de despegue a negro profundo interestelar.
        /// - 0% a 3%: Azul celeste diurno Rayleigh (Tierra al nivel del mar).
        /// - 3% a 7%: Azul cobalto estratosférico (20 km a 50 km).
        /// - 7% a 11%: Índigo violáceo / Línea de Kármán (100 km).
        /// - >11%: Negro espacial profundo (0.003, 0.003, 0.008) donde brillan las estrellas.
        /// </summary>
        private void UpdateSkyColorAndAtmosphere()
        {
            if (povCamera == null) return;

            // Antimateria y Alcubierre operan suspendidos en órbita espacial (nunca están en atmósfera densa)
            if (activeMode != PropulsionMode.Chemical)
            {
                povCamera.backgroundColor = new Color(0.003f, 0.004f, 0.010f);
                povCamera.clearFlags = CameraClearFlags.SolidColor;
                if (cloudWispsPS != null && cloudWispsPS.gameObject.activeSelf)
                {
                    cloudWispsPS.gameObject.SetActive(false);
                }
                return;
            }

            // Química: Fase 1 Ascenso atmosférico terrestre real (h = 0..120 km)
            if (distanceCoveredKm < 180.0 && flightProgress < 0.08f)
            {
                float t = Mathf.Clamp01((float)(distanceCoveredKm / 140.0));

                Color skySeaLevel = new Color(0.36f, 0.68f, 0.98f);
                Color skyStrato = new Color(0.10f, 0.24f, 0.62f);
                Color skyKarman = new Color(0.025f, 0.035f, 0.11f);
                Color spaceBlack = new Color(0.003f, 0.003f, 0.008f);

                Color currentSky;
                if (t < 0.45f)
                {
                    currentSky = Color.Lerp(skySeaLevel, skyStrato, t / 0.45f);
                }
                else if (t < 0.85f)
                {
                    currentSky = Color.Lerp(skyStrato, skyKarman, (t - 0.45f) / 0.40f);
                }
                else
                {
                    currentSky = Color.Lerp(skyKarman, spaceBlack, (t - 0.85f) / 0.15f);
                }

                povCamera.backgroundColor = currentSky;
                povCamera.clearFlags = CameraClearFlags.SolidColor;

                if (cloudWispsPS != null)
                {
                    bool showClouds = isFlying && (distanceCoveredKm < 45.0);
                    if (cloudWispsPS.gameObject.activeSelf != showClouds)
                    {
                        cloudWispsPS.gameObject.SetActive(showClouds);
                    }
                }
            }
            else if (flightProgress >= 0.88f && (currentTargetName.Contains("Marte") || currentTargetName.Contains("Venus") || currentTargetName.Contains("Tierra")))
            {
                float tRe = (flightProgress - 0.88f) / 0.12f;
                // Marte: cielo caramelo/cobrizo con dispersión Mie CO2; Venus: bruma sulfúrica densa ámbar
                Color targetSky = currentTargetName.Contains("Marte")
                    ? new Color(0.68f, 0.42f, 0.30f)
                    : (currentTargetName.Contains("Venus") ? new Color(0.78f, 0.62f, 0.24f) : new Color(0.36f, 0.68f, 0.98f));
                povCamera.backgroundColor = Color.Lerp(new Color(0.003f, 0.003f, 0.008f), targetSky, tRe);
                povCamera.clearFlags = CameraClearFlags.SolidColor;

                if (cloudWispsPS != null && cloudWispsPS.gameObject.activeSelf)
                {
                    cloudWispsPS.gameObject.SetActive(false);
                }
            }
            else
            {
                povCamera.backgroundColor = new Color(0.003f, 0.003f, 0.008f);
                povCamera.clearFlags = CameraClearFlags.SolidColor;

                if (cloudWispsPS != null && cloudWispsPS.gameObject.activeSelf)
                {
                    cloudWispsPS.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// El horizonte curvo de la Tierra retrocede hacia abajo y atrás durante el ascenso a órbita.
        /// </summary>
        private void UpdateEarthHorizon()
        {
            // 1. SOL A ESCALA ANGULAR REAL SEGÚN DISTANCIA AL SOL (UA):
            // En Mercurio (0.39 UA) es enorme; en Tierra (1 UA) normal; en Urano/Neptuno minúsculo; fuera del Sistema Solar (>85 UA) desaparece
            bool inVenusThickCloud = (activeMode == PropulsionMode.Chemical && flightProgress >= 0.94f && currentTargetName.Contains("Venus"));
            bool showSun = (distanceToSunAU < 85.0) && !inVenusThickCloud && !currentTargetName.Contains("Sol");
            if (sunDiskObj != null)
            {
                if (sunDiskObj.activeSelf != showSun) sunDiskObj.SetActive(showSun);
                if (showSun)
                {
                    float sunOrbitRad = (float)((simElapsedTimeEarthSec / 86400.0) * 12.2) * Mathf.Deg2Rad + 0.85f;
                    float radiusXZ = 115f;
                    float sx = Mathf.Sin(sunOrbitRad) * radiusXZ;
                    float sz = 28f + Mathf.Cos(sunOrbitRad) * radiusXZ;
                    float sy = 26f + Mathf.Sin(sunOrbitRad * 0.5f) * 10f;
                    sunDiskObj.transform.localPosition = new Vector3(sx, sy, sz);
                    sunDiskObj.transform.Rotate(0f, 6f * Time.deltaTime, 0f, Space.Self);

                    // Diámetro angular inversamente proporcional a la distancia en UA: theta ~ 1 / d_AU
                    float angularScale = Mathf.Clamp(6.2f / (float)System.Math.Max(0.32, distanceToSunAU), 0.35f, 22.0f);
                    sunDiskObj.transform.localScale = Vector3.one * angularScale;
                }
            }

            // Luz direccional solar (con tinte cobrizo-azulado en Marte y difuso en Venus)
            if (ambientSunLight != null)
            {
                if (sunDiskObj != null && showSun)
                {
                    Vector3 lightDirToScene = (transform.position - sunDiskObj.transform.position).normalized;
                    if (lightDirToScene.sqrMagnitude > 0.001f)
                        ambientSunLight.transform.rotation = Quaternion.LookRotation(lightDirToScene, Vector3.up);
                }
                bool onMars = (activeMode == PropulsionMode.Chemical && flightProgress >= 0.92f && currentTargetName.Contains("Marte"));
                ambientSunLight.color = inVenusThickCloud
                    ? new Color(0.95f, 0.74f, 0.34f)
                    : (onMars ? new Color(0.92f, 0.78f, 0.76f) : new Color(1f, 0.98f, 0.93f));
                ambientSunLight.intensity = inVenusThickCloud ? 0.85f : Mathf.Clamp(1.45f / (float)System.Math.Sqrt(System.Math.Max(0.4, distanceToSunAU)), 0.45f, 2.2f);
            }

            if (earthHorizonObj == null) return;

            // 2. TIERRA: Nunca atraviesa el interior de la nave y se aleja según distancia REAL recorrida (no 28% de 5 UA!)
            bool landedOnMoon = (flightProgress >= 0.98f && currentTargetName.Contains("Luna"));
            bool nearEarthDeparture = (distanceCoveredKm < 450000.0) && (flightProgress < 0.25f) && !(isDisembarked && IsOnSolidGround());
            bool showEarth = nearEarthDeparture || landedOnMoon;

            if (earthHorizonObj.activeSelf != showEarth)
            {
                earthHorizonObj.SetActive(showEarth);
            }

            if (showEarth)
            {
                if (landedOnMoon)
                {
                    // Desde la Luna (384,400 km): Tierra azul rotando en el cielo lunar con fases solares dinámicas
                    earthHorizonObj.transform.localScale = Vector3.one * 8.5f;
                    earthHorizonObj.transform.localPosition = new Vector3(-16f, 24f, 68f);
                    float earthSpinDeg = (float)((simElapsedTimeEarthSec / 86400.0) * 360.0) % 360f;
                    earthHorizonObj.transform.localRotation = Quaternion.Euler(18f, earthSpinDeg, -14f);
                }
                else
                {
                    // Alejamiento físico real desde la superficie terrestre (0 km) hasta espacio profundo (450,000 km)
                    // Garantizado SIEMPRE debajo de Y = -18 m para no superponerse jamás al interior de la nave
                    float tDep = Mathf.Clamp01((float)(System.Math.Log10(1.0 + distanceCoveredKm) / 5.65));
                    float radiusScale = Mathf.Lerp(180f, 12f, tDep);
                    float topClearanceY = -20f - (tDep * 45f); // Borde superior siempre al menos 20m debajo del suelo de cabina
                    float centerY = topClearanceY - (radiusScale * 0.5f);
                    float centerZ = Mathf.Lerp(22f, -35f, tDep);

                    earthHorizonObj.transform.localScale = Vector3.one * radiusScale;
                    earthHorizonObj.transform.localPosition = Quaternion.Euler(-coursePitchOffsetDeg * 0.25f, -courseYawOffsetDeg * 0.35f, 0f) * new Vector3(0f, centerY, centerZ);
                    earthHorizonObj.transform.Rotate(0f, 1.8f * Time.deltaTime, 0f, Space.Self);
                }

                // Proyección real de luz y sombra solar sobre la Tierra
                if (earthHorizonRenderer != null && earthHorizonRenderer.material != null && sunDiskObj != null)
                {
                    Vector3 earthToSunWorld = (sunDiskObj.transform.position - earthHorizonObj.transform.position).normalized;
                    earthHorizonRenderer.material.SetVector("_SunDir", new Vector4(earthToSunWorld.x, earthToSunWorld.y, earthToSunWorld.z, 0f));
                }
            }

            // Iluminación solar dinámica sobre el planeta destino 3D
            if (proximityPlanetObj != null && proximityPlanetObj.activeSelf && planetRenderer != null && planetRenderer.material != null && sunDiskObj != null)
            {
                Vector3 planetToSunWorld = (sunDiskObj.transform.position - proximityPlanetObj.transform.position).normalized;
                planetRenderer.material.SetVector("_SunDir", new Vector4(planetToSunWorld.x, planetToSunWorld.y, planetToSunWorld.z, 0f));
            }
        }

        /// <summary>
        /// Óptica estelar cinemática de alta fidelidad:
        /// - En atmósfera (<10%): estrellas atenuadas por dispersión solar.
        /// - En espacio (>10%): brillo pleno, blancas y policromáticas sin colapsar.
        /// - Aceleración relativista: efecto headlight (beaming) y corrimiento Doppler cian/ámbar.
        /// </summary>
        private void UpdateStarfieldOptics()
        {
            if (starFieldPS == null || stars == null) return;
            starFieldPS.transform.localRotation = Quaternion.Euler(-coursePitchOffsetDeg, -courseYawOffsetDeg, 0f);

            double speedAbs = System.Math.Abs(currentVelocityKms);
            bool hasMotion = isFlying && speedAbs > 0.01;
            bool isWarpActive = (activeMode == PropulsionMode.WarpDrive && hasMotion);

            // Fracción relativista real beta = v / c (acotada < 0.995 para aberración óptica)
            float beta = isWarpActive
                ? Mathf.Clamp01((float)(velocityFractionC / 15.0))
                : Mathf.Clamp((float)(speedAbs / SpaceConstants.SpeedOfLight_kms), 0f, 0.995f);

            // Velocidad visual estrictamente proporcional a la velocidad física real (si v == 0 -> partículas quietas!)
            float streamSpeed = 0f;
            if (hasMotion)
            {
                if (isWarpActive)
                {
                    streamSpeed = 14f + Mathf.Clamp((float)velocityFractionC, 0.2f, 20f) * 2.4f;
                }
                else
                {
                    float logSpeed = Mathf.Log10(1f + (float)speedAbs);
                    streamSpeed = Mathf.Clamp(logSpeed * 2.6f + beta * 38f, 0.25f, 48f);
                }
            }

            // Factor de atenuación atmosférica: en Química oculta estrellas cerca del suelo; Antimateria/Warp están en órbita
            float atmosphereVisibility = (activeMode == PropulsionMode.Chemical && flightProgress < 0.14f)
                ? Mathf.Clamp01((flightProgress - 0.04f) / 0.10f)
                : 1.0f;

            // Radio del anillo de Einstein para distorsión de fotones en burbuja de Alcubierre
            float einsteinRingRadius = isWarpActive ? (3.2f + 1.2f * Mathf.Clamp01((float)velocityFractionC / 10.0f)) : 0f;

            for (int i = 0; i < MaxStars; i++)
            {
                // Avance continuo en Z únicamente si la nave tiene velocidad real != 0
                if (hasMotion)
                {
                    float dirSign = currentVelocityKms >= 0.0 ? 1f : -1f;
                    starZDepths[i] -= streamSpeed * dirSign * Time.deltaTime;
                    if (starZDepths[i] < 3.2f)
                    {
                        starZDepths[i] = 52.0f;
                        starBaseCoords[i] = new Vector3(Random.Range(-20f, 20f), Random.Range(-13f, 13f), 0f);
                    }
                    else if (starZDepths[i] > 54.0f)
                    {
                        starZDepths[i] = 3.5f;
                        starBaseCoords[i] = new Vector3(Random.Range(-20f, 20f), Random.Range(-13f, 13f), 0f);
                    }
                }

                float bx = starBaseCoords[i].x;
                float by = starBaseCoords[i].y;
                float px = bx;
                float py = by;

                if (isWarpActive)
                {
                    // Lente gravitacional de Alcubierre: los fotones se desvían radialmente alrededor de la garganta frontal (theta < 0)
                    float r = Mathf.Sqrt(bx * bx + by * by);
                    float rSafe = Mathf.Max(0.45f, r);
                    float thetaFactor = PropulsionPhysics.EvaluateAlcubierreShape(rSafe * 0.35f, 2.0f, 1.4f);
                    float deflection = (einsteinRingRadius * einsteinRingRadius) / (rSafe + 1.55f);
                    float radialScale = (rSafe + deflection * (0.55f + 0.45f * thetaFactor)) / rSafe;
                    px = bx * radialScale;
                    py = by * radialScale;
                }
                else if (beta > 0.015f)
                {
                    // Aberración relativista exacta de Einstein: cos(theta') = (cos(theta) + beta) / (1 + beta * cos(theta))
                    float rXY = Mathf.Sqrt(bx * bx + by * by);
                    float zDist = Mathf.Max(3.2f, starZDepths[i]);
                    float cosTheta = zDist / Mathf.Sqrt(rXY * rXY + zDist * zDist);
                    float cosPrime = Mathf.Clamp((cosTheta + beta) / (1f + beta * cosTheta), -0.999f, 0.999f);
                    float sinPrime = Mathf.Sqrt(Mathf.Max(0f, 1f - cosPrime * cosPrime));
                    float newR = zDist * (sinPrime / Mathf.Max(0.05f, cosPrime));
                    if (rXY > 0.001f)
                    {
                        float ratio = Mathf.Clamp(newR / rXY, 0.22f, 1.0f);
                        px = bx * ratio;
                        py = by * ratio;
                    }
                }

                stars[i].position = new Vector3(px, py, starZDepths[i]);

                // Tamaño y estiramiento relativista / de fotones
                float streak = !hasMotion ? 1.0f : (isWarpActive ? (1.6f + beta * 2.2f) : (1.0f + beta * 3.4f));
                stars[i].startSize = 0.22f * streak;

                // Color espectral con corrimiento Doppler real y anillo de fotones Warp
                Color c = starBaseColors[i];
                if (isWarpActive)
                {
                    float dist = Mathf.Sqrt(px * px + py * py);
                    if (Mathf.Abs(dist - einsteinRingRadius * 1.35f) < 1.8f)
                    {
                        // Acumulación de fotones con blueshift en el borde de la burbuja
                        c = Color.Lerp(c, new Color(0.55f, 0.96f, 1.0f, 1f), 0.85f);
                    }
                    else if (dist > einsteinRingRadius * 2.1f)
                    {
                        // Redshift en la zona de expansión posterior
                        c = Color.Lerp(c, new Color(0.95f, 0.38f, 0.22f, 0.85f), 0.65f);
                    }
                }
                else if (beta > 0.03f)
                {
                    float dist = Mathf.Sqrt(px * px + py * py);
                    if (dist < 6.0f)
                    {
                        // Blueshift frontal hacia el cian/ultravioleta
                        c = Color.Lerp(c, new Color(0.25f, 0.92f, 1.0f, 1f), Mathf.Clamp01(beta * 1.8f));
                    }
                    else
                    {
                        // Redshift periférico hacia el ámbar/rojo
                        c = Color.Lerp(c, new Color(1f, 0.35f, 0.12f, 0.78f), Mathf.Clamp01(beta * 1.4f));
                    }
                }

                // Atenuar con la atmósfera terrestre
                c.a = atmosphereVisibility;
                stars[i].startColor = c;
            }

            starFieldPS.SetParticles(stars, MaxStars);
        }

        private void UpdateCosmicDust()
        {
            if (cosmicDustPS == null) return;

            // Activo sólo en el vacío espacial Y cuando la velocidad real > 0 (si v == 0 las partículas quedan quietas)
            double speedAbs = System.Math.Abs(currentVelocityKms);
            bool inMovingSpace = isFlying && (speedAbs > 0.05) && (activeMode != PropulsionMode.Chemical || flightProgress >= 0.10f);
            if (cosmicDustPS.gameObject.activeSelf != inMovingSpace)
            {
                cosmicDustPS.gameObject.SetActive(inMovingSpace);
            }
            if (inMovingSpace)
            {
                var main = cosmicDustPS.main;
                float simSpeed = Mathf.Clamp(Mathf.Log10(1f + (float)speedAbs) * 0.9f, 0.15f, 4.5f);
                main.simulationSpeed = simSpeed;
            }
        }

        private void UpdateWarpHaloVisual()
        {
            // Campo métrico de distorsión de Alcubierre visible TANTO desde cabina como desde el exterior cuando está en vuelo Warp activo
            bool isWarpActive = (activeMode == PropulsionMode.WarpDrive && isFlying && System.Math.Abs(currentVelocityKms) > 10000.0);
            if (warpTorusHaloObj != null)
            {
                if (warpTorusHaloObj.activeSelf != isWarpActive)
                {
                    warpTorusHaloObj.SetActive(isWarpActive);
                }

                if (isWarpActive)
                {
                    // Desde afuera, el campo de ondas envuelve la nave completa; desde adentro, rodea el parabrisas frontal
                    warpTorusHaloObj.transform.localPosition = isDisembarked
                        ? new Vector3(0f, 0.45f, -3.2f)
                        : new Vector3(0f, 0.30f, 8.5f);
                    float envScale = isDisembarked ? 1.85f : 1.0f;

                    float wScale = Mathf.Clamp((float)velocityFractionC / 10f, 0.25f, 2.5f);
                    float pulse = (1.0f + 0.06f * Mathf.Sin(Time.time * (5f + wScale * 2f))) * envScale;
                    if (warpLensRingInner != null)
                    {
                        warpLensRingInner.localScale = Vector3.one * pulse;
                        warpLensRingInner.Rotate(0f, 0f, 28f * wScale * Time.deltaTime, Space.Self);
                    }
                    if (warpLensRingOuter != null)
                    {
                        warpLensRingOuter.localScale = Vector3.one * (1.0f + 0.08f * Mathf.Cos(Time.time * 4.2f)) * envScale;
                        warpLensRingOuter.Rotate(0f, 0f, -18f * wScale * Time.deltaTime, Space.Self);
                    }
                    if (warpMetricWaveRing != null)
                    {
                        float waveT = (Time.time * (0.9f + 0.35f * wScale)) % 1.0f;
                        float zWave = Mathf.Lerp(10.5f, -1.5f, waveT) * envScale;
                        float rWave = Mathf.Lerp(0.55f, 1.55f, waveT) * envScale;
                        warpMetricWaveRing.localPosition = new Vector3(0f, 0f, zWave);
                        warpMetricWaveRing.localScale = Vector3.one * rWave;
                    }
                }
            }
        }

        /// <summary>
        /// El cuerpo astronómico de destino crece respetando magnitudes astronómicas reales:
        /// - Estrellas (Alfa Centauri, Sol, Sirio): colosos gigantescos en el fondo (sin chocar con la nave).
        /// - Gigantes gaseosos (Júpiter, Saturno, Urano, Neptuno): colosos masivos que la nave orbita a distancia segura.
        /// - Planetas terrestres / Luna: horizonte creciente hasta la transición al suelo de aterrizaje.
        /// </summary>
        private void UpdateProximityPlanetFacsimile()
        {
            if (proximityPlanetObj == null) return;

            bool shouldShow = (flightProgress >= 0.12f) && !(isDisembarked && IsOnSolidGround());
            if (proximityPlanetObj.activeSelf != shouldShow)
            {
                proximityPlanetObj.SetActive(shouldShow);
            }

            if (shouldShow)
            {
                float tCruise = Mathf.InverseLerp(0.12f, 0.84f, flightProgress);
                float tApproach = Mathf.InverseLerp(0.84f, 1.0f, flightProgress);

                bool isStarTarget = currentTargetName.Contains("Sol") || currentTargetName.Contains("Centauri") ||
                                    currentTargetName.Contains("Próxima") || currentTargetName.Contains("Sirio") ||
                                    currentTargetName.Contains("Sagitario") || currentTargetName.Contains("Andrómeda");
                bool isGasGiant = currentTargetName.Contains("Júpiter") || currentTargetName.Contains("Saturno") ||
                                  currentTargetName.Contains("Urano") || currentTargetName.Contains("Neptuno");
                bool isSurfaceLanding = canLandOnCurrentTarget;
                bool isBlackHole = currentTargetName.Contains("Sagitario") || currentTargetName.Contains("Agujero") || currentTargetName.Contains("Cygnus");

                float targetDiameter;
                float targetZ;
                float targetY;
                float targetX = 0f;

                if (isStarTarget)
                {
                    // Estrellas colosales: visibles desde lejos y gigantescas en órbita segura (nunca chocan con la proa)
                    targetDiameter = (flightProgress < 0.84f)
                        ? Mathf.Lerp(2.5f, 45f, Mathf.Pow(tCruise, 1.8f))
                        : Mathf.Lerp(45f, 340f, Mathf.Pow(tApproach, 1.35f));
                    targetZ = Mathf.Lerp(480f, 320f, flightProgress);
                    targetY = Mathf.Lerp(8f, -25f, tApproach);
                }
                else if (isGasGiant)
                {
                    // Gigantes gaseosos colosales (Júpiter/Saturno): se orbitan a distancia segura dominando el horizonte
                    targetDiameter = (flightProgress < 0.84f)
                        ? Mathf.Lerp(1.8f, 36f, Mathf.Pow(tCruise, 1.7f))
                        : Mathf.Lerp(36f, 235f, Mathf.Pow(tApproach, 1.3f));
                    targetZ = Mathf.Lerp(420f, 215f, flightProgress);
                    targetY = Mathf.Lerp(4f, -38f, tApproach);
                    targetX = Mathf.Lerp(0f, 28f, tApproach); // Ligeramente ladeado en órbita para lucir su inmensidad junto a la nave
                }
                else if (isSurfaceLanding)
                {
                    // Planetas terrestres / Luna: aproximación hacia aterrizaje superficial
                    targetDiameter = (flightProgress < 0.84f)
                        ? Mathf.Lerp(1.2f, 24f, Mathf.Pow(tCruise, 1.6f))
                        : Mathf.Lerp(24f, 130f, Mathf.Pow(tApproach, 1.45f));
                    targetZ = (flightProgress < 0.84f) ? Mathf.Lerp(340f, 160f, tCruise) : Mathf.Lerp(160f, 78f, tApproach);
                    targetY = (flightProgress < 0.84f) ? 2f : Mathf.Lerp(2f, -68f, Mathf.Pow(tApproach, 1.35f));
                }
                else
                {
                    // Órbita de Antimateria / Alcubierre sobre cuerpo terrestre
                    targetDiameter = (flightProgress < 0.84f)
                        ? Mathf.Lerp(1.2f, 24f, Mathf.Pow(tCruise, 1.6f))
                        : Mathf.Lerp(24f, 110f, Mathf.Pow(tApproach, 1.35f));
                    targetZ = Mathf.Lerp(340f, 135f, flightProgress);
                    targetY = Mathf.Lerp(2f, -24f, tApproach);
                }

                proximityPlanetObj.transform.localScale = Vector3.one * targetDiameter;
                if (!isBlackHole)
                {
                    proximityPlanetObj.transform.Rotate(Vector3.up, 3.5f * Time.deltaTime, Space.Self);
                }
                if (proximitySaturnRingObj != null && proximitySaturnRingObj.activeSelf)
                {
                    // Órbita continua de los 950 asteroides/hielo de los anillos de Saturno
                    proximitySaturnRingObj.transform.Rotate(Vector3.up, 8.5f * Time.deltaTime, Space.Self);
                }
                if (proximityBlackHoleObj != null && proximityBlackHoleObj.activeSelf && povCamera != null)
                {
                    // Orientar el plano relativista del agujero negro hacia la cámara (sombra + disco de acreción + lente)
                    proximityBlackHoleObj.transform.rotation = Quaternion.LookRotation(
                        proximityBlackHoleObj.transform.position - povCamera.transform.position,
                        povCamera.transform.up);
                }

                Vector3 planetOffset = Quaternion.Euler(-coursePitchOffsetDeg, -courseYawOffsetDeg, 0f) * new Vector3(targetX, targetY, targetZ);
                proximityPlanetObj.transform.localPosition = planetOffset;
            }
        }

        private void UpdateCockpitShake()
        {
            if (activeMode == PropulsionMode.WarpDrive)
            {
                CurrentShakeOffset = Vector3.zero;
                return;
            }

            if (!isFlying)
            {
                CurrentShakeOffset = Vector3.Lerp(CurrentShakeOffset, Vector3.zero, Time.deltaTime * 8f);
                return;
            }

            bool targetHasAtmosphere = (currentTargetName.Contains("Tierra") || currentTargetName.Contains("Marte") || currentTargetName.Contains("Venus"));
            float currentShakeLevel = 0f;

            if (flightProgress < 0.11f)
            {
                // FASE 1: Ascenso atmosférico terrestre (Max-Q y turbulencia de aire)
                float tAtm = 1.0f - (flightProgress / 0.11f);
                currentShakeLevel = 0.003f + tAtm * 0.016f;
            }
            else if (flightProgress >= 0.88f && targetHasAtmosphere)
            {
                // FASE 3: Reentrada hipersónica en atmósfera de destino
                float tReentry = (flightProgress - 0.88f) / 0.12f;
                currentShakeLevel = 0.002f + tReentry * 0.014f;
            }
            else
            {
                // FASE 2: Crucero en el vacío espacial (Sin resistencia aerodinámica)
                if (activeMode == PropulsionMode.Chemical)
                {
                    // Leve zumbido mecánico de turbobomba a 34.000 RPM
                    currentShakeLevel = 0.0012f;
                }
                else
                {
                    // Viga de antimateria: silencio inercial suave
                    currentShakeLevel = 0.0f;
                }
            }

            if (currentShakeLevel > 0.0001f)
            {
                shakeIntensity = currentShakeLevel;
                float freq = (flightProgress < 0.11f || (flightProgress >= 0.88f && targetHasAtmosphere)) ? 26f : 45f;
                CurrentShakeOffset = new Vector3(
                    (Mathf.PerlinNoise(Time.time * freq, 0f) - 0.5f) * shakeIntensity,
                    (Mathf.PerlinNoise(0f, Time.time * freq) - 0.5f) * shakeIntensity,
                    0f
                );
            }
            else
            {
                CurrentShakeOffset = Vector3.Lerp(CurrentShakeOffset, Vector3.zero, Time.deltaTime * 6f);
            }
        }

        private static Texture2D CreateSoftGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                    float alpha = Mathf.Clamp01(1.0f - dist);
                    alpha = Mathf.Pow(alpha, 1.8f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }
    }
}
