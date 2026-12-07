using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Drives the bundled right-hand FBX using its rest directions, independent of FBX bone roll.
internal sealed class FirstPersonGrip
{
    private static readonly string[] Names = { "Thumb", "Index", "Middle", "Ring", "Little" };
    private readonly GameObject model;
    private readonly Transform wrist;
    private readonly Quaternion modelFromPalm;
    private readonly Finger[] fingers = new Finger[5];
    private readonly GripSurface surface = new GripSurface();
    private readonly List<Material> materials = new List<Material>();
    private readonly float thumbSide;
    private bool pinching;
    private float close;

    public const float PinchThreshold = 0.035f;

    public static FirstPersonGrip Create(GameObject asset)
    {
        if (asset == null) return null;
        GameObject model = Object.Instantiate(asset);
        model.name = "Shop right hand (view)";
        model.SetActive(false);
        var byName = new Dictionary<string, Transform>();
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
        var required = new List<string> { "ShopWrist", "PalmGuide", "ForwardGuide" };
        foreach (string name in Names)
        {
            required.Add(name + "1");
            required.Add(name + "2");
            required.Add(name + "3");
            required.Add(name + "Tip");
        }
        foreach (string name in required)
        {
            if (byName.ContainsKey(name)) continue;
            Debug.LogError("Right Hand Model needs ShopRightHand.fbx with exposed bones. Missing joint: " + name, asset);
            Object.Destroy(model);
            return null;
        }
        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;
        return new FirstPersonGrip(model, byName);
    }

    private FirstPersonGrip(GameObject instance, Dictionary<string, Transform> bones)
    {
        model = instance;
        wrist = bones["ShopWrist"];
        Transform forward = bones["ForwardGuide"];
        Transform up = bones["PalmGuide"];
        // Calibrate from the authored ten-centimetre landmark, including import-unit conversions.
        model.transform.localScale *= 0.1f / Mathf.Max(0.00001f, Vector3.Distance(wrist.position, forward.position));
        Quaternion bind = Quaternion.LookRotation(forward.position - wrist.position, up.position - wrist.position);
        modelFromPalm = Quaternion.Inverse(bind) * model.transform.rotation;
        thumbSide = Mathf.Sign(Vector3.Dot(bones["Index1"].position - bones["Little1"].position, bind * Vector3.right));
        for (int i = 0; i < fingers.Length; i++)
        {
            string n = Names[i];
            fingers[i] = new Finger(bones[n + "1"], bones[n + "2"], bones[n + "3"], bones[n + "Tip"], bind);
        }
        SetMaterials();
    }

    // Start before the object's colliders are switched off.
    public void BeginHold(Rigidbody body, Collider[] colliders, HandGripMode mode)
    {
        surface.Capture(body, colliders);
        pinching = mode == HandGripMode.Pinch ||
                   (mode == HandGripMode.Auto && surface.SizeRadius < PinchThreshold);
        close = 0f;
    }

    public void SetVisible(bool visible)
    {
        if (model != null && model.activeSelf != visible) model.SetActive(visible);
    }

    public void Translate(Vector3 offset) { model.transform.position += offset; }

    // Enclose the actual posed wrist, palm and fingers around the held root.
    // This protects the hand, rather than acting as a full character collision rig.
    public float CollisionRadius(Vector3 itemRoot)
    {
        float radius = Vector3.Distance(itemRoot, wrist.position) + 0.04f;
        foreach (Finger finger in fingers)
            radius = Mathf.Max(radius, finger.CollisionRadius(itemRoot));
        return radius;
    }

    public void Dispose()
    {
        Object.Destroy(model);
        foreach (Material mat in materials) Object.Destroy(mat);
    }

    public void Pose(Camera camera)
    {
        Transform view = camera.transform;
        // Fingers point across the frame and away from the eye; the sleeve runs toward the lower right.
        Quaternion palm = view.rotation * Quaternion.LookRotation(
            new Vector3(-0.51f, 0.25f, 0.82f), new Vector3(-0.10f, 0.91f, -0.38f));
        close = Mathf.MoveTowards(close, 1f, Time.deltaTime * 10f);
        float r = surface.Radius(-(palm * Vector3.up));
        Vector3 gripCenter = pinching
            ? new Vector3(thumbSide * 0.039f, 0.032f + 0.23f * r, 0.096f + 0.30f * r)
            : new Vector3(0f, 0.014f + r, 0.071f);
        Vector3 wristPosition = surface.Center - palm * gripCenter;

        model.transform.rotation = palm * modelFromPalm;
        model.transform.position += wristPosition - wrist.position;
        for (int i = 0; i < fingers.Length; i++)
        {
            Finger finger = fingers[i];
            finger.Reset();
            if (pinching && i >= 2)
            {
                finger.Relax(palm, close);
                continue;
            }

            Vector3 direction;
            if (pinching)
            {
                direction = palm * (i == 0
                    ? new Vector3(0.57f * thumbSide, -0.17f, -0.80f).normalized
                    : new Vector3(-0.44f * thumbSide, 0.36f, 0.82f).normalized);
            }
            else
            {
                Vector3 near = (finger.Base - surface.Center).normalized;
                Vector3 sweep = palm * (i == 0
                    ? new Vector3(0.90f * thumbSide, 0.18f, 0.23f)
                    : finger.ForwardInPalm);
                Vector3 tangent = Vector3.ProjectOnPlane(sweep, near).normalized;
                float radius = Mathf.Max(0.012f, surface.Radius(near) + finger.Pad);
                // On smaller objects a shorter surface arc avoids overcurling the thumb.
                float reachFraction = Mathf.Lerp(0.72f, 0.84f, Mathf.InverseLerp(0.035f, 0.07f, radius));
                float arc = Mathf.Clamp(finger.Length * reachFraction / radius, 0.16f, 2.45f);
                direction = (near * Mathf.Cos(arc) + tangent * Mathf.Sin(arc)).normalized;
            }

            Vector3 target = surface.Center + direction * (surface.Radius(direction) + finger.Pad);
            finger.Reach(target, surface.Center, palm, close);
        }
    }

    private void SetMaterials()
    {
        Material source = GraphicsSettings.currentRenderPipeline != null
            ? GraphicsSettings.currentRenderPipeline.defaultMaterial : null;
        var colors = new Dictionary<string, Color32> {
            { "HandSkin", new Color32(193, 143, 115, 255) }, { "Nail", new Color32(214, 162, 148, 255) },
            { "Sleeve", new Color32(71, 43, 72, 255) }, { "Braid", new Color32(170, 119, 56, 255) }
        };
        var assigned = new Dictionary<string, Material>();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            string key = renderer.name.Contains("Nail") ? "Nail" :
                         renderer.name.StartsWith("Braid") ? "Braid" : renderer.name;
            if (!colors.TryGetValue(key, out Color32 tint)) continue;
            if (!assigned.TryGetValue(key, out Material mat))
            {
                Material basis = source != null ? source : renderer.sharedMaterial;
                if (basis == null) continue;
                mat = new Material(basis);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", key == "Nail" ? 0.48f : 0.23f);
                materials.Add(mat);
                assigned.Add(key, mat);
            }
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
        }
    }

    private sealed class Finger
    {
        private readonly Transform[] joints;
        private readonly Quaternion[] rest;
        private readonly float a, b, c;
        public readonly float Length, Pad;
        public readonly Vector3 ForwardInPalm;
        public Vector3 Base => joints[0].position;

        public Finger(Transform first, Transform second, Transform third, Transform tip, Quaternion basis)
        {
            joints = new[] { first, second, third, tip };
            rest = new[] { first.localRotation, second.localRotation, third.localRotation };
            a = Vector3.Distance(first.position, second.position);
            b = Vector3.Distance(second.position, third.position);
            c = Vector3.Distance(third.position, tip.position);
            Length = a + b + c;
            Pad = 0.0025f;
            ForwardInPalm = (Quaternion.Inverse(basis) * (second.position - first.position)).normalized;
        }

        public void Reset()
        {
            for (int i = 0; i < 3; i++) joints[i].localRotation = rest[i];
        }

        public float CollisionRadius(Vector3 center)
        {
            float radius = 0f;
            foreach (Transform joint in joints)
                radius = Mathf.Max(radius, Vector3.Distance(center, joint.position) + 0.02f);
            return radius;
        }

        private void Aim(int i, Vector3 direction, float blend)
        {
            Transform bone = joints[i];
            Vector3 old = joints[i + 1].position - bone.position;
            if (old.sqrMagnitude < 1e-10f || direction.sqrMagnitude < 1e-10f) return;
            Quaternion to = Quaternion.FromToRotation(old, direction) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, to, blend);
        }

        public void Relax(Quaternion palm, float curl)
        {
            Vector3 forward = palm * ForwardInPalm;
            Vector3 up = Vector3.ProjectOnPlane(palm * Vector3.up, forward).normalized;
            for (int i = 0; i < 3; i++)
            {
                float angle = Mathf.Lerp(7f + 13f * i, 30f + 46f * i, curl) * Mathf.Deg2Rad;
                Aim(i, forward * Mathf.Cos(angle) + up * Mathf.Sin(angle), 1f);
            }
        }

        // Three phalanges in a bending plane. The distal joint follows the middle joint.
        public void Reach(Vector3 target, Vector3 center, Quaternion palm, float blend)
        {
            Vector3 delta = target - Base;
            float distance = delta.magnitude;
            if (distance < 0.0001f) return;
            Vector3 along = delta / distance;
            Vector3 outside = Vector3.ProjectOnPlane((Base + target) * 0.5f - center, along);
            if (outside.sqrMagnitude < 1e-8f) outside = Vector3.ProjectOnPlane(palm * ForwardInPalm, along);
            if (outside.sqrMagnitude < 1e-8f) outside = Vector3.ProjectOnPlane(palm * Vector3.up, along);
            outside.Normalize();
            float low = 0f, high = 105f * Mathf.Deg2Rad;
            for (int n = 0; n < 12; n++)
            {
                float bend = (low + high) * 0.5f;
                float x = a + b * Mathf.Cos(bend) + c * Mathf.Cos(1.7f * bend);
                float y = b * Mathf.Sin(bend) + c * Mathf.Sin(1.7f * bend);
                if (x * x + y * y > distance * distance) low = bend;
                else high = bend;
            }
            float middle = (low + high) * 0.5f;
            float end = 1.7f * middle;
            float start = Mathf.Atan2(b * Mathf.Sin(middle) + c * Mathf.Sin(end),
                                      a + b * Mathf.Cos(middle) + c * Mathf.Cos(end));
            for (int i = 0; i < 3; i++)
            {
                float angle = i == 0 ? start : (i == 1 ? start - middle : start - end);
                Aim(i, along * Mathf.Cos(angle) + outside * Mathf.Sin(angle), blend);
            }
        }
    }
}
