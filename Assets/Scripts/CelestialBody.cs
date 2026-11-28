using UnityEngine;

namespace Alcubierre
{
    public enum BodyCategory
    {
        Star,
        Planet,
        Moon,
        DeepSpaceRegion,
        InterstellarStar,
        Galaxy
    }

    /// <summary>
    /// Representa un cuerpo o hito astronómico dentro del escenario con representación visual normalizada y órbitas coherentes.
    /// Incorpora dinámica orbital Kepleriana en tiempo real (traslación orbital y rotación axial).
    /// </summary>
    public class CelestialBody : MonoBehaviour
    {
        [Header("Datos Astronómicos Reales")]
        public string bodyName = "Tierra";
        public BodyCategory category = BodyCategory.Planet;
        public double realDistanceAU = 1.0;            // Distancia orbital media al Sol en UA
        public double distanceFromEarthKm = 0.0;       // Distancia de referencia desde la Tierra en km
        public double realRadiusKm = 6371.0;           // Radio físico del cuerpo
        public double massKg = 5.97219e24;             // Masa real del cuerpo en kg (gravedad Newtoniana)
        public double mu_Km3s2 = 398600.4418;          // Parámetro gravitacional estándar GM (km^3/s^2)
        public double surfaceGravityMs2 = 9.80665;     // Gravedad superficial g = GM / R^2 (m/s^2)
        public double escapeVelocityKms = 11.186;      // Velocidad de escape v_esc = sqrt(2GM / R) (km/s)
        public float orbitalPeriodDays = 365.25f;      // Periodo orbital derivado de 3ª Ley de Kepler
        public float rotationSpeed = 0.85f;            // Velocidad de rotación visual serena sobre su eje (0.85°/s)

        [Header("Propiedades Atmosféricas y de Superficie")]
        public bool hasAtmosphere = false;             // ¿Posee atmósfera que genere fricción/arrastre aerodinámico?
        public double surfaceAirDensityKgM3 = 0.0;     // Densidad atmosférica superficial rho_0 (kg/m^3)
        public double atmosphereScaleHeightKm = 8.5;   // Altura de escala barométrica H (km)
        public bool canLandOnSurface = true;           // ¿Tiene superficie sólida de posado o requiere inserción orbital?

        [Header("Representación Visual & Órbita Kepleriana")]
        public Sprite bodySprite;
        public Color orbitColor = new Color(0.2f, 0.6f, 1.0f, 0.35f);
        public float visualRadius = 1.0f;              // Diámetro visual normalizado en unidades Unity
        public bool isReferenceOrigin = false;        // ¿Es el planeta Tierra de origen?
        public Vector3 orbitCenter = new Vector3(-14f, 0f, 0f); // Centro orbital (Sol por defecto)
        public CelestialBody parentBody = null;       // Cuerpo primario (ej. Tierra para la Luna)
        public float orbitRadius = 0f;                 // Semieje mayor orbital visual (a)
        public float eccentricity = 0.06f;             // Excentricidad orbital elíptica (0 = círculo, >0 = elipse Kepleriana)
        public float orbitTiltDeg = 0f;                // Orientación del perihelio en grados
        public float currentOrbitalAngle = 0f;         // Anomalía orbital actual en grados
        public float orbitalAngularSpeed = 0f;         // Velocidad angular media en grados por segundo
        public bool enableOrbitalMotion = true;

        private SpriteRenderer spriteRenderer;
        private LineRenderer orbitLine;
        private Transform planetMeshTransform;
        private Material planetShaderMat;

        public Vector2 VisualPosition => transform.position;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        }

        private void Start()
        {
            // Escala normalizada de la esfera/planeta: visualRadius determina el tamaño exacto
            transform.localScale = Vector3.one * visualRadius;

            ConfigurePhysicalProperties();
            InitializeOrbit(orbitCenter, parentBody);
            BuildProceduralPlanetVisual();
            SetupOrbitLine();
        }

        private void Update()
        {
            // La traslación orbital se gestiona de forma centralizada por SimulationManager con timeWarpMultiplier,
            // pero si corre de forma aislada rota suavemente sobre su eje.
            if (orbitalAngularSpeed == 0f)
            {
                transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
            }
        }

        public void ConfigurePhysicalProperties()
        {
            hasAtmosphere = (bodyName.Contains("Tierra") || bodyName.Contains("Marte") || bodyName.Contains("Venus"));

            canLandOnSurface = !(bodyName.Contains("Sol") || bodyName.Contains("Júpiter") ||
                                 bodyName.Contains("Saturno") || bodyName.Contains("Urano") ||
                                 bodyName.Contains("Neptuno") || bodyName.Contains("Púlsar") ||
                                 bodyName.Contains("PSR") || bodyName.Contains("Agujero") ||
                                 bodyName.Contains("Cygnus") || category == BodyCategory.Galaxy ||
                                 category == BodyCategory.DeepSpaceRegion);

            // Asignación de masas reales (kg), radios físicos (km) y atmósferas reales
            if (bodyName.Contains("Sol")) { massKg = 1.98847e30; realRadiusKm = 696340.0; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Mercurio")) { massKg = 3.3011e23; realRadiusKm = 2439.7; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Venus")) { massKg = 4.8675e24; realRadiusKm = 6051.8; surfaceAirDensityKgM3 = 65.0; atmosphereScaleHeightKm = 15.9; }
            else if (bodyName.Contains("Tierra")) { massKg = SpaceConstants.EarthMassKg; realRadiusKm = 6371.0; surfaceAirDensityKgM3 = SpaceConstants.EarthSeaLevelAirDensity; atmosphereScaleHeightKm = SpaceConstants.EarthAtmScaleHeightKm; }
            else if (bodyName.Contains("Luna")) { massKg = SpaceConstants.MoonMassKg; realRadiusKm = 1737.4; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Marte")) { massKg = 6.4171e23; realRadiusKm = 3389.5; surfaceAirDensityKgM3 = 0.020; atmosphereScaleHeightKm = 11.1; }
            else if (bodyName.Contains("Ceres") || bodyName.Contains("Asteroide")) { massKg = 9.3835e20; realRadiusKm = 469.7; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Júpiter")) { massKg = 1.8982e27; realRadiusKm = 69911.0; surfaceAirDensityKgM3 = 0.16; atmosphereScaleHeightKm = 27.0; }
            else if (bodyName.Contains("Saturno")) { massKg = 5.6834e26; realRadiusKm = 58232.0; surfaceAirDensityKgM3 = 0.19; atmosphereScaleHeightKm = 59.5; }
            else if (bodyName.Contains("Urano")) { massKg = 8.6810e25; realRadiusKm = 25362.0; surfaceAirDensityKgM3 = 0.42; atmosphereScaleHeightKm = 27.7; }
            else if (bodyName.Contains("Neptuno")) { massKg = 1.02413e26; realRadiusKm = 24622.0; surfaceAirDensityKgM3 = 0.45; atmosphereScaleHeightKm = 19.7; }
            else if (bodyName.Contains("Plutón")) { massKg = 1.303e22; realRadiusKm = 1188.3; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Púlsar") || bodyName.Contains("PSR")) { massKg = 2.78e30; realRadiusKm = 12.0; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Cygnus") || bodyName.Contains("Agujero")) { massKg = 4.21e31; realRadiusKm = 62.0; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Próxima") || bodyName.Contains("Centauri")) { massKg = 2.428e29; realRadiusKm = 107280.0; surfaceAirDensityKgM3 = 0.0; }
            else if (bodyName.Contains("Sagitario") || bodyName.Contains("Centro")) { massKg = 8.54e36; realRadiusKm = 12000000.0; surfaceAirDensityKgM3 = 0.0; }
            else if (category == BodyCategory.Galaxy) { massKg = 2.98e42; realRadiusKm = 1.0e18; surfaceAirDensityKgM3 = 0.0; }
            else { massKg = 1.0e24; realRadiusKm = 3000.0; surfaceAirDensityKgM3 = 0.0; }

            // Derivación directa de parámetros gravitacionales Newtonianos desde la masa real
            double rMeters = System.Math.Max(1000.0, realRadiusKm * 1000.0);
            mu_Km3s2 = (SpaceConstants.GravitationalConstant_G * massKg) / 1e9;
            surfaceGravityMs2 = (SpaceConstants.GravitationalConstant_G * massKg) / (rMeters * rMeters);
            escapeVelocityKms = System.Math.Sqrt(2.0 * SpaceConstants.GravitationalConstant_G * massKg / rMeters) / 1000.0;

            // Excentricidades orbitales elípticas (1ª Ley de Kepler) y orientación del perihelio
            if (bodyName.Contains("Mercurio")) { eccentricity = 0.24f; orbitTiltDeg = 22f; }
            else if (bodyName.Contains("Venus")) { eccentricity = 0.05f; orbitTiltDeg = -15f; }
            else if (bodyName.Contains("Tierra")) { eccentricity = 0.06f; orbitTiltDeg = 8f; }
            else if (bodyName.Contains("Luna")) { eccentricity = 0.11f; orbitTiltDeg = 18f; }
            else if (bodyName.Contains("Marte")) { eccentricity = 0.14f; orbitTiltDeg = -28f; }
            else if (bodyName.Contains("Ceres")) { eccentricity = 0.12f; orbitTiltDeg = 35f; }
            else if (bodyName.Contains("Júpiter")) { eccentricity = 0.09f; orbitTiltDeg = 12f; }
            else if (bodyName.Contains("Saturno")) { eccentricity = 0.10f; orbitTiltDeg = -18f; }
            else if (bodyName.Contains("Urano")) { eccentricity = 0.08f; orbitTiltDeg = 25f; }
            else if (bodyName.Contains("Neptuno")) { eccentricity = 0.06f; orbitTiltDeg = -10f; }
            else if (bodyName.Contains("Plutón")) { eccentricity = 0.27f; orbitTiltDeg = 32f; }
            else { eccentricity = 0.0f; orbitTiltDeg = 0f; }
        }

        public void InitializeOrbit(Vector3 center, CelestialBody parent = null)
        {
            orbitCenter = center;
            parentBody = parent;

            Vector3 pivot = (parentBody != null) ? parentBody.transform.position : orbitCenter;
            orbitRadius = Vector2.Distance(new Vector2(transform.position.x, transform.position.y),
                                           new Vector2(pivot.x, pivot.y));

            currentOrbitalAngle = Mathf.Atan2(transform.position.y - pivot.y, transform.position.x - pivot.x) * Mathf.Rad2Deg;

            // Velocidad orbital derivada físicamente de la 3ª Ley de Kepler Newtoniana: omega = sqrt(G * M_central / a^3)
            if (category == BodyCategory.Star || category == BodyCategory.Galaxy || category == BodyCategory.DeepSpaceRegion || category == BodyCategory.InterstellarStar)
            {
                orbitalAngularSpeed = 0f;
                orbitalPeriodDays = 0f;
            }
            else if (parentBody != null && bodyName.Contains("Luna"))
            {
                double aMeters = 384400.0 * 1000.0; // Semieje mayor real Tierra-Luna (384,400 km)
                double omegaRadPerSec = System.Math.Sqrt(SpaceConstants.GravitationalConstant_G * (parentBody.massKg + massKg) / (aMeters * aMeters * aMeters));
                orbitalAngularSpeed = (float)(omegaRadPerSec * Mathf.Rad2Deg);
                orbitalPeriodDays = (float)((2.0 * System.Math.PI / omegaRadPerSec) / 86400.0);
            }
            else
            {
                double aMeters = System.Math.Max(0.25, realDistanceAU) * SpaceConstants.KmPerAU * 1000.0;
                double centralMass = SpaceConstants.SolarMassKg + massKg;
                double omegaRadPerSec = System.Math.Sqrt(SpaceConstants.GravitationalConstant_G * centralMass / (aMeters * aMeters * aMeters));
                orbitalAngularSpeed = (float)(omegaRadPerSec * Mathf.Rad2Deg);
                orbitalPeriodDays = (float)((2.0 * System.Math.PI / omegaRadPerSec) / 86400.0);
            }
        }

        public Vector3 EvaluateEllipticalPosition(Vector3 focusCenter, float angleRad)
        {
            float a = orbitRadius;
            float e = Mathf.Clamp(eccentricity, 0f, 0.45f);
            float b = a * Mathf.Sqrt(1f - e * e);
            // Foco desplazado en -a*e (Sol en el foco de la elipse según 1ª Ley de Kepler)
            float lx = a * (Mathf.Cos(angleRad) - e);
            float ly = b * Mathf.Sin(angleRad);
            float tiltRad = orbitTiltDeg * Mathf.Deg2Rad;
            float rx = lx * Mathf.Cos(tiltRad) - ly * Mathf.Sin(tiltRad);
            float ry = lx * Mathf.Sin(tiltRad) + ly * Mathf.Cos(tiltRad);
            return new Vector3(focusCenter.x + rx, focusCenter.y + ry, 0f);
        }

        public void UpdateOrbitalMotion(float timeMultiplier, float dt)
        {
            if (!enableOrbitalMotion) return;

            // 1. Rotación axial 3D visible de la esfera planetaria sobre su propio eje
            float visualSpinMult = Mathf.Clamp(timeMultiplier, 0.2f, 60.0f);
            if (planetMeshTransform != null)
            {
                planetMeshTransform.Rotate(0f, rotationSpeed * 14f * visualSpinMult * dt, 0f, Space.Self);
            }

            if (orbitalAngularSpeed > 0.0000001f)
            {
                // 2. Traslación orbital elíptica con 2ª Ley de Kepler (más rápido en perihelio, más lento en afelio)
                Vector3 pivot = (parentBody != null) ? parentBody.transform.position : orbitCenter;
                float radNow = currentOrbitalAngle * Mathf.Deg2Rad;
                float rRatio = Mathf.Max(0.45f, 1f - eccentricity * Mathf.Cos(radNow));
                float kepler2Factor = 1f / (rRatio * rRatio);

                float deltaAngle = orbitalAngularSpeed * kepler2Factor * timeMultiplier * dt;
                currentOrbitalAngle = (currentOrbitalAngle + deltaAngle) % 360f;
                transform.position = EvaluateEllipticalPosition(pivot, currentOrbitalAngle * Mathf.Deg2Rad);

                // 3. Si es satélite secundario (como la Luna), actualizar su elipse orbital móvil alrededor de la Tierra
                if (parentBody != null && orbitLine != null)
                {
                    Vector3 c = parentBody.transform.position;
                    for (int i = 0; i < 96; i++)
                    {
                        float angle = (i / 96f) * Mathf.PI * 2f;
                        Vector3 pt = EvaluateEllipticalPosition(c, angle);
                        pt.z = 0.15f;
                        orbitLine.SetPosition(i, pt);
                    }
                }
            }

            // 4. Actualizar dirección solar en el shader procedural para sombreado día/noche en tiempo real
            if (planetShaderMat != null && !bodyName.Contains("Sol"))
            {
                Vector3 toSun = (orbitCenter - transform.position);
                toSun.z = 12f; // Componente Z suave para relieve 3D visible desde cámara ortográfica 2D
                planetShaderMat.SetVector("_SunDir", new Vector4(toSun.normalized.x, toSun.normalized.y, toSun.normalized.z, 0f));
            }
        }

        public static Material CreatePlanetShaderMaterial(string name, Color fallbackColor, bool for2DMap = false)
        {
            Shader sh = Shader.Find("Alcubierre/ProceduralPlanet");
            if (sh == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Unlit");
                Material fb = new Material(lit);
                fb.color = fallbackColor;
                if (fb.HasProperty("_BaseColor")) fb.SetColor("_BaseColor", fallbackColor);
                return fb;
            }

            Material m = new Material(sh);
            float style = 2f;
            Color c1 = fallbackColor;
            Color c2 = fallbackColor * 0.55f;
            Color rim = new Color(0.55f, 0.75f, 1f, 1f);
            float rimPow = 3.0f;
            float rimInt = 0.65f;
            float spin = 0.14f;

            if (name.Contains("Sol") || name.Contains("Próxima") || name.Contains("Centauri") || name.Contains("Sirio"))
            {
                style = 0f;
                if (name.Contains("Próxima")) { c1 = new Color(1f, 0.35f, 0.18f); c2 = new Color(0.75f, 0.12f, 0.05f); rim = new Color(1f, 0.55f, 0.3f); }
                else if (name.Contains("Sirio")) { c1 = new Color(0.82f, 0.94f, 1f); c2 = new Color(0.45f, 0.72f, 1f); rim = new Color(0.9f, 0.98f, 1f); }
                else { c1 = new Color(1f, 0.85f, 0.25f); c2 = new Color(0.95f, 0.36f, 0.05f); rim = new Color(1f, 0.72f, 0.20f); }
                rimPow = 2.0f; rimInt = 1.45f; spin = 0.35f;
            }
            else if (name.Contains("Tierra"))
            {
                style = 1f;
                c1 = new Color(0.08f, 0.30f, 0.68f);
                c2 = new Color(0.18f, 0.48f, 0.22f);
                rim = new Color(0.32f, 0.78f, 1f);
                rimPow = 2.6f; rimInt = 1.05f; spin = 0.18f;
            }
            else if (name.Contains("Luna") || name.Contains("Mercurio") || name.Contains("Plutón") || name.Contains("Ceres"))
            {
                style = 2f;
                c1 = name.Contains("Plutón") ? new Color(0.78f, 0.68f, 0.58f) : new Color(0.74f, 0.74f, 0.77f);
                c2 = new Color(0.36f, 0.36f, 0.40f);
                rim = new Color(0.65f, 0.68f, 0.75f);
                rimPow = 4.2f; rimInt = 0.25f;
            }
            else if (name.Contains("Marte") || name.Contains("Venus"))
            {
                style = 3f;
                if (name.Contains("Venus")) { c1 = new Color(0.92f, 0.78f, 0.45f); c2 = new Color(0.72f, 0.52f, 0.24f); rim = new Color(1f, 0.88f, 0.55f); rimInt = 0.95f; }
                else { c1 = new Color(0.84f, 0.36f, 0.18f); c2 = new Color(0.45f, 0.16f, 0.09f); rim = new Color(0.95f, 0.55f, 0.35f); rimInt = 0.55f; }
            }
            else if (name.Contains("Júpiter") || name.Contains("Saturno") || name.Contains("Urano") || name.Contains("Neptuno"))
            {
                style = 4f;
                if (name.Contains("Júpiter")) { c1 = new Color(0.88f, 0.74f, 0.56f); c2 = new Color(0.65f, 0.38f, 0.24f); rim = new Color(0.95f, 0.82f, 0.65f); }
                else if (name.Contains("Saturno")) { c1 = new Color(0.92f, 0.84f, 0.60f); c2 = new Color(0.70f, 0.60f, 0.40f); rim = new Color(0.98f, 0.90f, 0.68f); }
                else if (name.Contains("Urano")) { c1 = new Color(0.55f, 0.88f, 0.94f); c2 = new Color(0.35f, 0.72f, 0.82f); rim = new Color(0.68f, 0.96f, 1f); }
                else { c1 = new Color(0.22f, 0.42f, 0.92f); c2 = new Color(0.10f, 0.22f, 0.68f); rim = new Color(0.42f, 0.68f, 1f); }
                rimInt = 0.75f; spin = 0.25f;
            }
            else if (name.Contains("Agujero") || name.Contains("Cygnus") || name.Contains("Sagitario") || name.Contains("Púlsar") || name.Contains("Andrómeda"))
            {
                style = 5f;
                c1 = Color.black;
                c2 = Color.black;
                rim = name.Contains("Púlsar") ? new Color(0.25f, 0.95f, 1f) : new Color(1f, 0.55f, 0.18f);
                rimPow = 1.8f; rimInt = 1.6f; spin = 0.6f;
            }

            m.SetColor("_BaseColor", c1);
            m.SetColor("_SecondaryColor", c2);
            m.SetColor("_RimColor", rim);
            m.SetFloat("_RimPower", rimPow);
            m.SetFloat("_RimIntensity", rimInt);
            m.SetFloat("_Style", style);
            m.SetFloat("_SpinSpeed", spin);
            m.SetFloat("_UnlitMap", for2DMap ? 1.0f : 0.0f);
            m.SetVector("_SunDir", new Vector4(-0.6f, 0.35f, 0.72f, 0f));
            return m;
        }

        private void BuildProceduralPlanetVisual()
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = false; // Reemplaza sprites PNG planos por esfera 3D con shader procedural
            }

            if (planetMeshTransform != null) return;

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = $"{bodyName}_3DGlobe";
            sphere.transform.SetParent(transform, false);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localScale = Vector3.one;
            sphere.transform.localRotation = Quaternion.Euler(14f, 0f, -12f);

            Collider col = sphere.GetComponent<Collider>();
            if (col != null) Destroy(col);

            planetShaderMat = CreatePlanetShaderMaterial(bodyName, orbitColor, for2DMap: true);
            sphere.GetComponent<MeshRenderer>().material = planetShaderMat;
            planetMeshTransform = sphere.transform;

            // Anillos 3D reales para Saturno, Urano o disco de acreción para Agujeros Negros
            if (bodyName.Contains("Saturno") || bodyName.Contains("Urano") || bodyName.Contains("Cygnus") || bodyName.Contains("Sagitario"))
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = $"{bodyName}_PlanetaryRings";
                ring.transform.SetParent(transform, false);
                ring.transform.localPosition = Vector3.zero;
                ring.transform.localRotation = Quaternion.Euler(72f, 0f, 18f);
                float ringRad = bodyName.Contains("Saturno") ? 2.15f : (bodyName.Contains("Urano") ? 1.65f : 2.35f);
                ring.transform.localScale = new Vector3(ringRad, 0.015f, ringRad);
                Collider rc = ring.GetComponent<Collider>();
                if (rc != null) Destroy(rc);

                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Material rMat = new Material(unlit);
                Color rCol = bodyName.Contains("Saturno")
                    ? new Color(0.86f, 0.78f, 0.56f, 0.65f)
                    : (bodyName.Contains("Urano") ? new Color(0.55f, 0.85f, 0.95f, 0.45f) : new Color(1f, 0.52f, 0.15f, 0.80f));
                rMat.color = rCol;
                if (rMat.HasProperty("_BaseColor")) rMat.SetColor("_BaseColor", rCol);
                ring.GetComponent<MeshRenderer>().material = rMat;
            }
        }

        public void SetupOrbitLine()
        {
            // Todos los planetas del sistema solar (incluyendo la Tierra) y la Luna muestran su órbita elíptica
            if (category == BodyCategory.Star || category == BodyCategory.InterstellarStar ||
                category == BodyCategory.Galaxy || category == BodyCategory.DeepSpaceRegion)
            {
                return;
            }

            if (orbitLine == null)
            {
                orbitLine = gameObject.AddComponent<LineRenderer>();
            }

            orbitLine.useWorldSpace = true;
            orbitLine.loop = true;
            orbitLine.positionCount = 96;
            orbitLine.startWidth = 0.055f;
            orbitLine.endWidth = 0.055f;

            var mat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            orbitLine.material = mat;
            Color lineCol = new Color(orbitColor.r, orbitColor.g, orbitColor.b, 0.42f);
            orbitLine.startColor = lineCol;
            orbitLine.endColor = lineCol;

            Vector3 pivot = (parentBody != null) ? parentBody.transform.position : orbitCenter;
            for (int i = 0; i < 96; i++)
            {
                float angle = (i / 96f) * Mathf.PI * 2f;
                Vector3 pt = EvaluateEllipticalPosition(pivot, angle);
                pt.z = 0.15f;
                orbitLine.SetPosition(i, pt);
            }
        }
    }
}
