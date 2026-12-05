using System.Collections.Generic;
using UnityEngine;

// A small placeholder sedan for the traffic draft. No external model is required.
internal sealed class BedroomTrafficCarFactory
{
    private readonly List<Material> materials = new List<Material>();
    private readonly Material[] paint;
    private readonly Material glass;
    private readonly Material rubber;
    private readonly Material metal;
    private readonly Material headlamp;
    private readonly Material taillamp;
    private readonly Mesh body;
    private readonly Mesh cabin;

    public BedroomTrafficCarFactory()
    {
        paint = new[]
        {
            MakeMaterial("Traffic Graphite", new Color(0.13f, 0.15f, 0.17f)),
            MakeMaterial("Traffic Burgundy", new Color(0.25f, 0.05f, 0.045f)),
            MakeMaterial("Traffic Silver", new Color(0.46f, 0.48f, 0.47f)),
            MakeMaterial("Traffic Navy", new Color(0.07f, 0.12f, 0.20f))
        };
        glass = MakeMaterial("Traffic Dark Glass", new Color(0.035f, 0.055f, 0.07f));
        rubber = MakeMaterial("Traffic Tires", new Color(0.035f, 0.035f, 0.035f));
        metal = MakeMaterial("Traffic Trim", new Color(0.27f, 0.29f, 0.30f));
        headlamp = MakeMaterial("Traffic Headlights", new Color(1f, 0.86f, 0.60f), 2.2f);
        taillamp = MakeMaterial("Traffic Taillights", new Color(0.95f, 0.035f, 0.015f), 1.8f);

        body = BuildLoft("Sedan Body", new[]
        {
            new Section(-2.10f, 0.73f, 0.38f, 0.78f),
            new Section(-1.75f, 0.86f, 0.32f, 0.92f),
            new Section(1.55f, 0.86f, 0.32f, 0.91f),
            new Section(2.10f, 0.73f, 0.38f, 0.74f)
        });
        cabin = BuildLoft("Sedan Cabin", new[]
        {
            new Section(-1.22f, 0.71f, 0.89f, 1.01f),
            new Section(-0.72f, 0.60f, 0.90f, 1.43f),
            new Section(0.45f, 0.61f, 0.90f, 1.43f),
            new Section(1.04f, 0.72f, 0.89f, 0.99f)
        });
    }

    public void Create(Transform root, int index, bool useHeadlights)
    {
        Material color = paint[index % paint.Length];
        AddMesh(root, "Body", body, color);
        AddMesh(root, "Cabin", cabin, glass);
        Part(root, "Roof", PrimitiveType.Cube, new Vector3(0f, 1.44f, -0.135f),
            new Vector3(1.18f, 0.055f, 1.18f), Quaternion.identity, color);
        Part(root, "Front bumper", PrimitiveType.Cube, new Vector3(0f, 0.4f, 2.10f),
            new Vector3(1.43f, 0.14f, 0.13f), Quaternion.identity, metal);
        Part(root, "Rear bumper", PrimitiveType.Cube, new Vector3(0f, 0.4f, -2.10f),
            new Vector3(1.43f, 0.14f, 0.13f), Quaternion.identity, metal);

        for (int side = -1; side <= 1; side += 2)
        {
            for (int axle = -1; axle <= 1; axle += 2)
            {
                Vector3 wheel = new Vector3(side * 0.79f, 0.33f, axle * 1.34f);
                Quaternion rotation = Quaternion.Euler(0f, 0f, 90f);
                Part(root, "Tire", PrimitiveType.Cylinder, wheel,
                    new Vector3(0.66f, 0.115f, 0.66f), rotation, rubber);
                Part(root, "Hubcap", PrimitiveType.Cylinder,
                    wheel + Vector3.right * side * 0.12f,
                    new Vector3(0.37f, 0.012f, 0.37f), rotation, metal);
            }

            Part(root, "Headlight", PrimitiveType.Cube, new Vector3(side * 0.54f, 0.66f, 2.11f),
                new Vector3(0.34f, 0.16f, 0.08f), Quaternion.identity, headlamp);
            Part(root, "Taillight", PrimitiveType.Cube, new Vector3(side * 0.54f, 0.66f, -2.11f),
                new Vector3(0.32f, 0.15f, 0.08f), Quaternion.identity, taillamp);
        }

        if (useHeadlights)
        {
            // One real light per car keeps the draft cheap to render.
            GameObject beam = new GameObject("Headlight Beam");
            beam.transform.SetParent(root, false);
            beam.transform.localPosition = new Vector3(0f, 0.62f, 2.18f);
            beam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
            Light light = beam.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.88f, 0.68f);
            light.range = 26f;
            light.spotAngle = 44f;
            light.intensity = 12f;
            light.shadows = LightShadows.None;
        }
    }

    private Material MakeMaterial(string name, Color color, float emission = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.45f);

        if (emission > 0f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
        }

        materials.Add(material);
        return material;
    }

    private static void AddMesh(Transform root, string name, Mesh mesh, Material material)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(root, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void Part(Transform root, string name, PrimitiveType type, Vector3 position,
        Vector3 scale, Quaternion rotation, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(root, false);
        part.transform.localPosition = position;
        part.transform.localRotation = rotation;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Object.Destroy(collider);
        }
    }

    private struct Section
    {
        public float z, width, bottom, top;

        public Section(float z, float width, float bottom, float top)
        {
            this.z = z;
            this.width = width;
            this.bottom = bottom;
            this.top = top;
        }

        public Vector3[] Corners()
        {
            float bevel = Mathf.Min(0.10f, (top - bottom) * 0.3f);
            return new[]
            {
                new Vector3(-width + bevel, bottom, z),
                new Vector3(width - bevel, bottom, z),
                new Vector3(width, bottom + bevel, z),
                new Vector3(width, top - bevel, z),
                new Vector3(width - bevel, top, z),
                new Vector3(-width + bevel, top, z),
                new Vector3(-width, top - bevel, z),
                new Vector3(-width, bottom + bevel, z)
            };
        }
    }

    private static Mesh BuildLoft(string name, Section[] sections)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        Vector3[] previous = sections[0].Corners();
        Cap(vertices, triangles, previous, false);

        for (int i = 1; i < sections.Length; i++)
        {
            Vector3[] next = sections[i].Corners();
            for (int j = 0; j < previous.Length; j++)
            {
                int k = (j + 1) % previous.Length;
                int start = vertices.Count;
                vertices.Add(previous[j]);
                vertices.Add(previous[k]);
                vertices.Add(next[k]);
                vertices.Add(next[j]);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            previous = next;
        }

        Cap(vertices, triangles, previous, true);
        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Cap(List<Vector3> vertices, List<int> triangles, Vector3[] ring, bool front)
    {
        int start = vertices.Count;
        vertices.AddRange(ring);
        for (int i = 1; i < ring.Length - 1; i++)
        {
            triangles.Add(start);
            triangles.Add(start + (front ? i : i + 1));
            triangles.Add(start + (front ? i + 1 : i));
        }
    }

    public void Dispose()
    {
        foreach (Material material in materials) Object.Destroy(material);
        Object.Destroy(body);
        Object.Destroy(cabin);
    }
}
