using UnityEngine;

namespace Alcubierre.Cockpit
{
    public enum ShipClickAction
    {
        MoveToPoint,
        VisitZone,
        ToggleDisembark,
        FocusConsole,
        SeatPilot
    }

    /// <summary>
    /// Etiqueta interactiva para desplazamiento por clic dentro y fuera de cada nave.
    /// </summary>
    public class ShipClickZoneTarget : MonoBehaviour
    {
        public ShipClickAction action = ShipClickAction.MoveToPoint;
        public int targetZoneIndex = -1;
        public string interactionLabel = "";
    }

    /// <summary>
    /// Utilidades compartidas de modelado 3D procedural para construir zonas interiores,
    /// mamparos con compuertas transitables, anillos toroidales Casimir/magnéticos y fuselajes exteriores.
    /// </summary>
    public static class ShipGeometryHelper
    {
        public static Mesh CreateHighResSphereMesh(int lonSegments = 56, int latSegments = 36, float radius = 0.5f)
        {
            Mesh mesh = new Mesh { name = "HighResPlanetSphere" };
            int vertCount = (lonSegments + 1) * (latSegments + 1);
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            int idx = 0;
            for (int lat = 0; lat <= latSegments; lat++)
            {
                float v = (float)lat / latSegments;
                float phi = v * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegments; lon++)
                {
                    float u = (float)lon / lonSegments;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(sinPhi * Mathf.Cos(theta), cosPhi, sinPhi * Mathf.Sin(theta));
                    verts[idx] = n * radius;
                    norms[idx] = n;
                    uvs[idx] = new Vector2(u, 1f - v);
                    idx++;
                }
            }

            int[] tris = new int[lonSegments * latSegments * 6];
            int t = 0;
            for (int lat = 0; lat < latSegments; lat++)
            {
                for (int lon = 0; lon < lonSegments; lon++)
                {
                    int cur = lat * (lonSegments + 1) + lon;
                    int next = cur + lonSegments + 1;

                    tris[t++] = cur;
                    tris[t++] = cur + 1;
                    tris[t++] = next;

                    tris[t++] = cur + 1;
                    tris[t++] = next + 1;
                    tris[t++] = next;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;

            Collider col = obj.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            Renderer ren = obj.GetComponent<Renderer>();
            if (ren != null && mat != null)
            {
                ren.material = mat;
            }
            return obj;
        }

        public static GameObject MakeClickable(GameObject obj, ShipClickAction action, int targetZoneIndex = -1, string label = "")
        {
            if (obj == null) return null;
            if (obj.GetComponent<Collider>() == null)
            {
                obj.AddComponent<BoxCollider>();
            }
            ShipClickZoneTarget target = obj.GetComponent<ShipClickZoneTarget>() ?? obj.AddComponent<ShipClickZoneTarget>();
            target.action = action;
            target.targetZoneIndex = targetZoneIndex;
            target.interactionLabel = label;
            return obj;
        }

        public static GameObject CreateClickablePortal(Transform parent, string name, Vector3 localPos, Vector3 size, ShipClickAction action, int zoneIndex = -1, string label = "")
        {
            GameObject portal = new GameObject(name);
            portal.transform.SetParent(parent, false);
            portal.transform.localPosition = localPos;
            BoxCollider col = portal.AddComponent<BoxCollider>();
            col.size = size;
            col.isTrigger = true;
            ShipClickZoneTarget target = portal.AddComponent<ShipClickZoneTarget>();
            target.action = action;
            target.targetZoneIndex = zoneIndex;
            target.interactionLabel = label;
            return portal;
        }

        /// <summary>
        /// Construye un mamparo transversal con una compuerta central abierta para poder caminar entre zonas.
        /// </summary>
        public static void CreateArchBulkhead(Transform parent, string namePrefix, float zPos, float totalWidth, float doorWidth, float floorY, float ceilingY, float thickness, Material wallMat, Material frameMat)
        {
            float height = ceilingY - floorY;
            float doorHeight = Mathf.Min(height - 0.30f, 1.95f);
            float sideWidth = Mathf.Max(0.25f, (totalWidth - doorWidth) * 0.5f);
            float sideCenterX = (doorWidth * 0.5f) + (sideWidth * 0.5f);
            float midY = (floorY + ceilingY) * 0.5f;

            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_WallLeft", parent,
                new Vector3(-sideCenterX, midY, zPos), new Vector3(sideWidth, height, thickness), wallMat);

            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_WallRight", parent,
                new Vector3(sideCenterX, midY, zPos), new Vector3(sideWidth, height, thickness), wallMat);

            float lintelHeight = Mathf.Max(0.25f, height - doorHeight);
            float lintelY = floorY + doorHeight + (lintelHeight * 0.5f);
            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_Lintel", parent,
                new Vector3(0f, lintelY, zPos), new Vector3(doorWidth, lintelHeight, thickness), wallMat);

            // Marco estructural visible alrededor de la compuerta
            float frameThick = 0.08f;
            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_FrameL", parent,
                new Vector3(-doorWidth * 0.5f, floorY + doorHeight * 0.5f, zPos), new Vector3(frameThick, doorHeight, thickness + 0.04f), frameMat);
            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_FrameR", parent,
                new Vector3(doorWidth * 0.5f, floorY + doorHeight * 0.5f, zPos), new Vector3(frameThick, doorHeight, thickness + 0.04f), frameMat);
            CreatePrimitive(PrimitiveType.Cube, $"{namePrefix}_FrameTop", parent,
                new Vector3(0f, floorY + doorHeight, zPos), new Vector3(doorWidth + frameThick * 2f, frameThick, thickness + 0.04f), frameMat);
        }

        /// <summary>
        /// Construye un anillo toroidal 3D segmentado (para anillos de Alcubierre, bobinas YBCO o toberas magnéticas).
        /// El anillo yace en el plano XY (eje de simetría Z).
        /// </summary>
        public static GameObject CreateTorusRing(Transform parent, string name, Vector3 localPos, float majorRadius, float tubeThickness, int segments, Material mainMat, Material glowStripMat = null)
        {
            GameObject ringRoot = new GameObject(name);
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.localPosition = localPos;

            float segLen = (2f * Mathf.PI * majorRadius / segments) * 1.08f;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * majorRadius;
                float y = Mathf.Sin(angle) * majorRadius;

                GameObject seg = CreatePrimitive(PrimitiveType.Cube, $"Seg_{i}", ringRoot.transform,
                    new Vector3(x, y, 0f), new Vector3(tubeThickness, segLen, tubeThickness * 1.35f), mainMat);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);

                if (glowStripMat != null && i % 2 == 0)
                {
                    CreatePrimitive(PrimitiveType.Cube, $"Glow_{i}", seg.transform,
                        new Vector3(-0.35f, 0f, 0f), new Vector3(0.35f, 0.88f, 0.45f), glowStripMat);
                }
            }
            return ringRoot;
        }

        /// <summary>
        /// Construye una esclusa física de desembarco (Airlock) con puerta escotilla y LEDs de estado.
        /// </summary>
        public static void CreateAirlockHatch(Transform parent, string name, Vector3 localPos, Quaternion localRot, Material frameMat, Material doorMat, Material indicatorMat)
        {
            GameObject airlock = new GameObject(name);
            airlock.transform.SetParent(parent, false);
            airlock.transform.localPosition = localPos;
            airlock.transform.localRotation = localRot;

            CreatePrimitive(PrimitiveType.Cube, "Airlock_Frame", airlock.transform, Vector3.zero, new Vector3(1.15f, 1.95f, 0.14f), frameMat);
            GameObject door = CreatePrimitive(PrimitiveType.Cube, "Airlock_Door", airlock.transform, new Vector3(0f, 0f, -0.04f), new Vector3(0.90f, 1.75f, 0.08f), doorMat);
            MakeClickable(door, ShipClickAction.ToggleDisembark, 3, "Esclusa Exterior (Clic para bajar / subir)");
            CreatePrimitive(PrimitiveType.Cylinder, "Airlock_Wheel", airlock.transform, new Vector3(0.22f, 0f, -0.10f), new Vector3(0.22f, 0.03f, 0.22f), frameMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cube, "Airlock_StatusLED", airlock.transform, new Vector3(0f, 0.78f, -0.09f), new Vector3(0.32f, 0.06f, 0.04f), indicatorMat);
        }

        public static Light CreateZoneLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range = 7.5f)
        {
            GameObject lightObj = new GameObject(name);
            lightObj.transform.SetParent(parent, false);
            lightObj.transform.localPosition = localPos;
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            return l;
        }
    }
}
