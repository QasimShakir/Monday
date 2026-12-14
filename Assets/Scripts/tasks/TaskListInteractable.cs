using System.Collections;
using UnityEngine;

public class TaskListInteractable : MonoBehaviour
{
    [SerializeField] SkinnedMeshRenderer scroll;
    [SerializeField] float unrollSeconds = 1.5f;   // how long the unroll takes
    [Tooltip("Grows the Box Collider at the start of the game so it covers the rolled-up scroll " +
             "(the collider fitted in the editor only covers the flat sheet, which the crosshair misses).")]
    [SerializeField] bool fitColliderToRolledScroll = true;
    [Tooltip("How far the collider reaches above the top of the rolled scroll (world units). Bigger = easier to aim at.")]
    [SerializeField] float extraHeight = 2.5f;

    bool opened, busy;
    int shapeCount;

    void Awake()
    {
        if (scroll == null) scroll = GetComponentInChildren<SkinnedMeshRenderer>();
    }

    void Start()
    {
        shapeCount = scroll != null && scroll.sharedMesh != null ? scroll.sharedMesh.blendShapeCount : 0;
        Debug.Log("TaskList scroll has " + shapeCount + " blendshapes");
        SetRoll(1f);   // start rolled up
        if (fitColliderToRolledScroll) FitColliderToScroll();
    }

    // Makes the Box Collider cover both the flat sheet it was fitted to and the rolled-up scroll
    void FitColliderToScroll()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null || scroll == null) return;

        // The scroll's current (rolled) shape, in this object's local space
        var baked = new Mesh();
        scroll.BakeMesh(baked, false);
        Vector3[] verts = baked.vertices;
        Destroy(baked);
        if (verts.Length == 0) return;

        Bounds b = new Bounds(box.center, box.size);   // keep the flat sheet covered too
        foreach (Vector3 v in verts)
            b.Encapsulate(transform.InverseTransformPoint(scroll.transform.TransformPoint(v)));

        // Stretch it straight up, above the top of the roll
        Vector3 up = transform.InverseTransformVector(Vector3.up * extraHeight);
        b.Encapsulate(new Bounds(b.center + up, b.size));
        box.center = b.center;
        box.size = b.size;
    }

    // Call this from your Interactable's On Interact event
    public void Interact()
    {
        if (busy) return;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        busy = true;
        if (TutorialManager.Instance != null) TutorialManager.Instance.NotifyTaskListInteracted();

        if (!opened)
        {
            opened = true;
            float t = 0f;
            while (t < unrollSeconds)
            {
                t += Time.deltaTime;
                SetRoll(1f - Mathf.Clamp01(t / unrollSeconds));
                yield return null;
            }
            SetRoll(0f);
        }

        TaskListPopup.Instance.Open();
        busy = false;
    }

    // 0 = flat, 1 = fully rolled
    void SetRoll(float roll)
    {
        if (scroll == null || shapeCount < 2) return;

        float pos = Mathf.Clamp01(roll) * (shapeCount - 1);
        int i = Mathf.Min(Mathf.FloorToInt(pos), shapeCount - 2);
        float frac = pos - i;

        for (int k = 0; k < shapeCount; k++) scroll.SetBlendShapeWeight(k, 0f);
        scroll.SetBlendShapeWeight(i, (1f - frac) * 100f);
        scroll.SetBlendShapeWeight(i + 1, frac * 100f);
    }
}