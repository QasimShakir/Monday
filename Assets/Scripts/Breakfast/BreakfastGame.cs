using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Runs the breakfast game (omelette and orange juice). Put it on an empty object in the scene.
//
// The player starts it by pressing E on the recipe note (its Interactable calls Begin()).
// A recipe card then lists the steps; they have to be done in order. Everything is done by
// hand: carry an item, aim at another one and press (or hold) E. PlayerInteractor asks this
// script what E does via UsePrompt() and Use().
//
// The items come from Tools > Breakfast > Create Fridge Items / Create Counter Items and are
// found automatically. The hands-on parts after whisking are in BreakfastGame.Hands.cs.
// Things that can go wrong: dropped eggs smash, the omelette burns if
// it stays on the heat too long, and overfilling the glass spills juice.
public partial class BreakfastGame : MonoBehaviour
{
    public enum Step
    {
        NotStarted, Gather, CrackEggs, AddMilk, Whisk, HeatPan, PourEggs, Cook, Plate,
        SqueezeOranges, PourJuice, Eat, Done
    }

    enum Action { None, Crack, Milk, TipOut, Whisk, PourEggs, Stir, Scrape, ToPlate, Squeeze, PourJuice, Eat, Knob }

    public static BreakfastGame Instance { get; private set; }

    [Header("Scene")]
    [Tooltip("A Box Collider (Is Trigger ticked) covering the counter top and a bit of space above it.")]
    public BoxCollider counterArea;
    [Tooltip("The recipe note's Interactable. Switched off once the game has started.")]
    public Interactable startNote;

    [Header("Task")]
    [Tooltip("Id of the task in TaskManager, also used for analytics.")]
    public string taskId = AnalyticsManager.BreakfastTask;
    [Tooltip("How the task reads on the task list.")]
    public string taskTitle = "I'm starving. Read the recipe note in the kitchen and make breakfast.";

    [Header("Recipe")]
    public int eggsNeeded = 2;
    public int orangesNeeded = 2;
    [Tooltip("How fast the marker moves on the cracking bar.")]
    public float crackMarkerSpeed = 1.1f;
    [Tooltip("Width of the green part of the cracking bar (0-1).")]
    public float crackZoneWidth = 0.18f;
    [Tooltip("Full circles of the mouse needed to whisk the eggs smooth.")]
    public float whiskCircles = 6f;

    [Header("Timing (seconds)")]
    [Tooltip("Seconds of pouring to fill the whole milk bar.")]
    public float secondsToFillMilkBar = 3f;
    [Tooltip("The right amount of milk, as a share of the milk bar (the green part is around it).")]
    public float milkTarget = 0.5f;
    [Tooltip("How far off the right amount is still fine (each way).")]
    public float milkTolerance = 0.08f;
    public float heatUpTime = 4f;
    public float coolDownTime = 3f;
    public float cookTime = 12f;
    [Tooltip("How long a cooked omelette can stay on the heat before it burns.")]
    public float secondsUntilBurnt = 30f;
    [Tooltip("Juice one orange gives (1 = a full glass).")]
    public float juicePerOrange = 0.55f;

    static readonly string[] StepTexts =
    {
        "",
        "Get 2 eggs, the milk and 2 oranges from the fridge onto the counter",
        "Crack 2 eggs into the bowl",
        "Add a splash of milk",
        "Whisk it smooth",
        "Put the pan on the stove and turn it on",
        "Pour the eggs into the hot pan",
        "Cook and stir, then turn the stove off",
        "Slide the omelette onto the plate",
        "Squeeze 2 oranges on the juicer",
        "Pour the juice into the glass",
        "Eat it at the counter",
    };

    static readonly Color Yolk = new Color(1f, 0.72f, 0.1f);
    static readonly Color Mixed = new Color(1f, 0.86f, 0.35f);
    static readonly Color Cooked = new Color(0.93f, 0.68f, 0.25f);
    static readonly Color Burnt = new Color(0.12f, 0.08f, 0.05f);
    static readonly Color Juice = new Color(1f, 0.55f, 0.05f);
    static readonly Color BurnerOff = new Color(0.12f, 0.12f, 0.13f);
    static readonly Color BurnerOn = new Color(0.25f, 0.5f, 1f);

    Step step = Step.NotStarted;
    BreakfastHud hud;
    readonly Dictionary<BreakfastItem.Role, BreakfastItem> items = new Dictionary<BreakfastItem.Role, BreakfastItem>();

    // Counter
    int eggsOnCounter, orangesOnCounter;
    bool milkOnCounter, plateOnCounter, glassOnCounter;

    // Bowl
    int eggsCracked;
    float milk;
    bool bowlRuined, pouringMilk;
    int lastMilkFrame = -10;
    Transform milkCarton, milkStream;
    Vector3 cartonLocalPos;
    Quaternion cartonLocalRot;
    float cartonTilt;

    // Cracking bar (the egg hovers over the bowl rim while it's up)
    bool crackActive, eggAnimating;
    float crackStart, crackZoneMin, crackZoneMax;
    int lastCrackFrame = -10;
    Transform crackEgg;
    Vector3 crackEggLocalPos;
    Quaternion crackEggLocalRot;
    float eggWidth, eggLength;

    // Whisk in the bowl
    Transform whiskTool;
    Vector3 whiskLocalPos, whiskHeadLocal;
    Quaternion whiskLocalRot;
    float whiskCircleAngle;

    // Whisking with the mouse
    float whiskDegrees;
    Vector2 lastMouseDir;
    bool whisking;
    int lastWhiskFrame = -10;
    FirstPersonController frozenController;
    PlayerLook frozenLook;
    bool controllerWasOn, lookWasOn;

    // Spares, so the game can't run out of eggs or oranges
    readonly Dictionary<Ingredient.Kind, GameObject> spareTemplates = new Dictionary<Ingredient.Kind, GameObject>();
    readonly Dictionary<Ingredient.Kind, List<Pose>> homes = new Dictionary<Ingredient.Kind, List<Pose>>();
    readonly Dictionary<Ingredient.Kind, Transform> homeParents = new Dictionary<Ingredient.Kind, Transform>();
    int restockIndex;
    float nextStockCheck;

    // Stove and pan
    bool stoveOn;
    float panHeat, doneness, overcook;
    bool burnt, cookedSaid, burningSaid;

    // Juice
    int orangesSqueezed;
    float juice, glassFill;

    public Step CurrentStep => step;
    public bool IsStarted => step != Step.NotStarted;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        // Put breakfast on the task list (locked until the tutorial unlocks it)
        if (TaskManager.Instance != null) TaskManager.Instance.Register(taskId, taskTitle);

        FindItems();
        BreakfastItem burner = Item(BreakfastItem.Role.Burner);
        if (burner != null) burner.SetGlow(BurnerOff, 0f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void FindItems()
    {
        items.Clear();
        foreach (BreakfastItem item in FindObjectsByType<BreakfastItem>(FindObjectsSortMode.None))
            if (!items.ContainsKey(item.role)) items.Add(item.role, item);
    }

    BreakfastItem Item(BreakfastItem.Role role)
    {
        items.TryGetValue(role, out BreakfastItem item);
        return item;
    }

    // Called by the recipe note's Interactable
    public void Begin()
    {
        if (step != Step.NotStarted) return;
        if (!TaskManager.CanStart(taskId)) return;
        if (counterArea == null)
        {
            Debug.LogError("[Breakfast] Counter Area isn't set on BreakfastGame.", this);
            return;
        }

        FindItems();
        foreach (BreakfastItem.Role role in System.Enum.GetValues(typeof(BreakfastItem.Role)))
            if (Item(role) == null) Debug.LogWarning("[Breakfast] No " + role + " in the scene.", this);

        RememberStock();

        step = Step.Gather;
        if (startNote != null) startNote.enabled = false;

        if (hud == null) hud = BreakfastHud.Create();
        hud.SetCardVisible(true);
        hud.Say("Eggs, milk and oranges are in the fridge.", 3f);
        RefreshCard();
    }

    public void Say(string message, float duration = 1.8f)
    {
        if (hud != null) hud.Say(message, duration);
    }

    // ---------- Using things (called by PlayerInteractor) ----------

    // What pressing E does when aiming at 'target' while carrying 'held' (null = empty hands).
    // Null when E does nothing here.
    public string UsePrompt(GameObject held, BreakfastItem target)
    {
        switch (GetAction(held, target))
        {
            case Action.Crack: return crackActive ? "Hit it now, in the green!" : "Crack egg";
            case Action.Milk: return "Pour milk (hold, let go in the green)";
            case Action.TipOut: return "Tip it out and start again";
            case Action.Whisk: return "Whisk (hold, and circle the mouse)";
            case Action.PourEggs: return "Pour (hold E, steer with the mouse)";
            case Action.Stir: return SpatulaPrompt();
            case Action.Scrape: return "Scrape out the burnt egg";
            case Action.ToPlate: return "Slide it out (hold E, line it up with the mouse)";
            case Action.Squeeze: return "Squeeze (hold E, twist the mouse left and right)";
            case Action.PourJuice: return "Pour (hold E, mouse up/down to tip)";
            case Action.Eat: return "Eat breakfast";
            case Action.Knob: return stoveOn ? "Turn stove off" : "Turn stove on";
        }
        return null;
    }

    string SpatulaPrompt()
    {
        if (flipped) return "Spatula (hold E)";
        if (spotsPushed >= spotsToPush) return "Flip it (hold E, flick the mouse up)";
        return "Push the runny spots (hold E, move the mouse)";
    }

    // Called every frame while UsePrompt() isn't null. pressed = E went down this frame, holding = E is down.
    public void Use(GameObject held, BreakfastItem target, bool pressed, bool holding)
    {
        Action action = GetAction(held, target);
        if (action == Action.Crack && crackActive && step == Step.CrackEggs) ShowCrackBar();
        if (action == Action.None || (!pressed && !holding)) return;

        if (action == Action.Knob) { if (pressed) ToggleStove(); return; }
        if (action == Action.Scrape) { if (pressed) ScrapeOut(); return; }
        if (action == Action.TipOut) { if (pressed) TipOutBowl(); return; }

        Step need = Needs(action);
        bool rightTime = step == need || (action == Action.Squeeze && step == Step.PourJuice);
        if (!rightTime)
        {
            if (pressed)
                Say(step < need ? "Not yet. First: " + StepTexts[(int)step].ToLower() : "That's done already.", 2.2f);
            return;
        }

        switch (action)
        {
            case Action.Crack: if (pressed) Crack(held); break;
            case Action.Milk: PourMilk(held); break;
            case Action.Whisk: DoWhisk(held); break;
            case Action.PourEggs: PourEggs(held, pressed); break;
            case Action.Stir: UseSpatula(held, pressed); break;
            case Action.ToPlate: SlideToPlate(held, pressed); break;
            case Action.Squeeze: SqueezeOrange(held, pressed); break;
            case Action.PourJuice: PourJuiceByHand(held, pressed); break;
            case Action.Eat: if (pressed) Eat(); break;
        }
    }

    Action GetAction(GameObject held, BreakfastItem target)
    {
        if (target == null) return Action.None;
        if (target.role == BreakfastItem.Role.StoveKnob) return Action.Knob;
        if (step == Step.NotStarted || step == Step.Done) return Action.None;

        Ingredient ingredient = held != null ? held.GetComponent<Ingredient>() : null;
        BreakfastItem tool = held != null ? held.GetComponent<BreakfastItem>() : null;
        bool holdingTool(BreakfastItem.Role r) => tool != null && tool.role == r;
        bool holdingFood(Ingredient.Kind k) => ingredient != null && ingredient.kind == k;

        switch (target.role)
        {
            case BreakfastItem.Role.Bowl:
                if (holdingFood(Ingredient.Kind.Egg)) return Action.Crack;
                if (holdingFood(Ingredient.Kind.Milk)) return Action.Milk;
                if (held == null && bowlRuined) return Action.TipOut;
                if (holdingTool(BreakfastItem.Role.Whisk)) return Action.Whisk;
                break;
            case BreakfastItem.Role.Pan:
                if (burnt && (held == null || holdingTool(BreakfastItem.Role.Spatula))) return Action.Scrape;
                if (holdingTool(BreakfastItem.Role.Bowl)) return Action.PourEggs;
                if (holdingTool(BreakfastItem.Role.Spatula)) return Action.Stir;
                break;
            case BreakfastItem.Role.Plate:
                if (holdingTool(BreakfastItem.Role.Pan)) return Action.ToPlate;
                if (held == null && step == Step.Eat) return Action.Eat;
                break;
            case BreakfastItem.Role.Juicer:
                if (holdingFood(Ingredient.Kind.Orange)) return Action.Squeeze;
                break;
            case BreakfastItem.Role.Glass:
                if (holdingTool(BreakfastItem.Role.Juicer)) return Action.PourJuice;
                break;
        }
        return Action.None;
    }

    static Step Needs(Action action)
    {
        switch (action)
        {
            case Action.Crack: return Step.CrackEggs;
            case Action.Milk: return Step.AddMilk;
            case Action.Whisk: return Step.Whisk;
            case Action.PourEggs: return Step.PourEggs;
            case Action.Stir: return Step.Cook;
            case Action.ToPlate: return Step.Plate;
            case Action.Squeeze: return Step.SqueezeOranges;
            case Action.PourJuice: return Step.PourJuice;
            case Action.Eat: return Step.Eat;
        }
        return Step.NotStarted;
    }

    // ---------- The actions ----------

    // First E brings the egg over the bowl rim and starts the bar; the second E strikes.
    // Green cracks it, too early is too soft (it bounces off), too late smashes it.
    void Crack(GameObject egg)
    {
        if (eggAnimating) return;

        if (!crackActive)
        {
            crackEgg = egg.transform;
            crackEggLocalPos = crackEgg.localPosition;
            crackEggLocalRot = crackEgg.localRotation;
            MeasureEgg(egg);
            StartCrackBar();
            return;
        }

        float hit = CrackMarker();
        crackActive = false;

        if (hit < crackZoneMin)
        {
            Say("Too soft, it didn't crack. Try again.", 2f);
            StartCoroutine(BounceEgg());
            return;
        }

        // Too hard or just right: the real egg goes, a copy plays the animation
        Material shell = EggMaterial(egg);
        Transform show = BreakfastFx.VisualCopy(egg);
        crackEgg = null;
        Destroy(egg);

        if (hit > crackZoneMax)
        {
            Say("Too hard! It smashed, shell everywhere. Get another egg.", 3f);
            StartCoroutine(SmashEgg(show, shell));
            return;
        }

        eggsCracked++;
        bool last = eggsCracked >= eggsNeeded;
        if (last) Advance(Step.AddMilk, "Perfect crack! Now a splash of milk.");
        else Say("Perfect crack! (" + eggsCracked + "/" + eggsNeeded + ")", 2f);
        StartCoroutine(CrackEggOpen(show, shell));
    }

    void StartCrackBar()
    {
        crackActive = true;
        crackStart = Time.time;
        float centre = Random.Range(0.4f + crackZoneWidth * 0.5f, 0.95f - crackZoneWidth * 0.5f);
        crackZoneMin = centre - crackZoneWidth * 0.5f;
        crackZoneMax = centre + crackZoneWidth * 0.5f;
        ShowCrackBar();
    }

    float CrackMarker() => Mathf.PingPong((Time.time - crackStart) * crackMarkerSpeed, 1f);

    // Every frame while aiming at the bowl: the bar, and the egg held over the rim
    void ShowCrackBar()
    {
        lastCrackFrame = Time.frameCount;
        if (hud != null) hud.ShowTiming("Press E when the marker is in the green", CrackMarker(), crackZoneMin, crackZoneMax);
        if (crackEgg != null && !eggAnimating) PoseEggOverRim(crackEgg, 0.9f);
    }

    // Looked away or the bar was cancelled: the egg goes back to the hand
    void CancelCrack()
    {
        crackActive = false;
        if (crackEgg != null && !eggAnimating)
        {
            crackEgg.localPosition = crackEggLocalPos;
            crackEgg.localRotation = crackEggLocalRot;
        }
    }

    void MeasureEgg(GameObject egg)
    {
        MeshFilter mf = egg.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Vector3 size = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
            eggWidth = Mathf.Min(size.x, size.z);
            eggLength = size.y;
        }
        else eggWidth = eggLength = 0.25f;
    }

    static Material EggMaterial(GameObject egg)
    {
        Renderer r = egg.GetComponentInChildren<Renderer>();
        return r != null ? r.sharedMaterial : null;
    }

    // The bowl's size and where it is (from its body mesh)
    bool BowlShape(out Vector3 centre, out float rimRadius, out float top, out float bottom)
    {
        centre = Vector3.zero; rimRadius = top = bottom = 0f;
        BreakfastItem bowl = Bowl();
        if (bowl == null) return false;

        Transform body = bowl.transform.Find("Body");
        Renderer r = body != null ? body.GetComponent<Renderer>() : bowl.GetComponentInChildren<Renderer>();
        if (r == null) return false;

        Bounds b = r.bounds;
        centre = new Vector3(b.center.x, b.max.y, b.center.z);
        rimRadius = Mathf.Min(b.extents.x, b.extents.z) * 0.92f;
        top = b.max.y;
        bottom = b.min.y;
        return true;
    }

    static Vector3 TowardPlayer(Vector3 from)
    {
        Camera cam = Camera.main;
        Vector3 d = cam != null ? cam.transform.position - from : Vector3.back;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.back;
    }

    // Egg lying on its side above the near edge of the bowl. gap = how far above the rim, in egg widths.
    void PoseEggOverRim(Transform egg, float gap)
    {
        if (!BowlShape(out Vector3 centre, out float rim, out _, out _)) return;
        Vector3 toPlayer = TowardPlayer(centre);
        Vector3 rimPoint = centre + toPlayer * rim;

        egg.rotation = Quaternion.LookRotation(toPlayer) * Quaternion.Euler(0f, 0f, 90f);
        Vector3 target = rimPoint + Vector3.up * (eggWidth * (0.5f + gap));
        egg.position += target - EggCentre(egg);
    }

    static Vector3 EggCentre(Transform egg)
    {
        Renderer r = egg.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : egg.position;
    }

    static IEnumerator Ease(float time, System.Action<float> step)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            step(Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        step(1f);
    }

    // Too soft: a tap on the rim and back up, then the bar starts again
    IEnumerator BounceEgg()
    {
        eggAnimating = true;
        Transform egg = crackEgg;
        if (egg != null)
        {
            yield return Ease(0.08f, k => { if (egg != null) PoseEggOverRim(egg, Mathf.Lerp(0.9f, 0f, k)); });
            yield return Ease(0.18f, k => { if (egg != null) PoseEggOverRim(egg, Mathf.Lerp(0f, 0.9f, k)); });
        }
        eggAnimating = false;
        if (egg != null && step == Step.CrackEggs) StartCrackBar();
    }

    // Just right: tap on the rim, over the middle of the bowl, the shell splits and the yolk drops in
    IEnumerator CrackEggOpen(Transform egg, Material shell)
    {
        eggAnimating = true;
        BowlShape(out Vector3 centre, out float rim, out _, out float bottom);
        Vector3 toPlayer = TowardPlayer(centre);
        Vector3 side = Vector3.Cross(Vector3.up, toPlayer).normalized;

        // Tap
        yield return Ease(0.09f, k => PoseEggOverRim(egg, Mathf.Lerp(0.9f, 0f, k)));
        yield return new WaitForSeconds(0.08f);

        // Over the middle, standing up
        Vector3 fromPos = EggCentre(egg);
        Quaternion fromRot = egg.rotation;
        Vector3 over = centre + Vector3.up * eggLength * 0.9f;
        Quaternion upright = Quaternion.LookRotation(toPlayer);
        yield return Ease(0.22f, k =>
        {
            egg.rotation = Quaternion.Slerp(fromRot, upright, k);
            egg.position += Vector3.Lerp(fromPos, over, k) - EggCentre(egg);
        });

        // Split into two halves
        Destroy(egg.gameObject);
        Vector3 shellScale = new Vector3(eggWidth, eggLength * 0.75f, eggWidth);
        Transform lower = BreakfastFx.ShellHalf(shell, over, upright, shellScale);
        Transform upper = BreakfastFx.ShellHalf(shell, over, upright * Quaternion.Euler(0f, 0f, 180f), shellScale);
        Transform yolk = BreakfastFx.Yolk(shell, Yolk, over, new Vector3(eggWidth * 0.6f, eggWidth * 0.45f, eggWidth * 0.6f));

        BreakfastItem bowl = Bowl();
        float landY = bowl != null && bowl.contents != null ? bowl.contents.transform.position.y : bottom;
        Quaternion lowerRot = lower.rotation, upperRot = upper.rotation;

        yield return Ease(0.35f, k =>
        {
            lower.position = over - side * eggWidth * 0.7f * k;
            upper.position = over + side * eggWidth * 0.7f * k;
            lower.rotation = Quaternion.AngleAxis(-55f * k, toPlayer) * lowerRot;
            upper.rotation = Quaternion.AngleAxis(55f * k, toPlayer) * upperRot;
            Vector3 p = yolk.position;
            p.y = Mathf.Lerp(over.y, landY, k * k);
            yolk.position = p;
        });

        Destroy(yolk.gameObject);
        bowl?.Show(true, Yolk);

        // Shells shrink away
        yield return Ease(0.25f, k =>
        {
            lower.localScale = shellScale * (1f - k);
            upper.localScale = shellScale * (1f - k);
        });
        Destroy(lower.gameObject);
        Destroy(upper.gameObject);
        eggAnimating = false;
    }

    // Too hard: slammed on the rim and bits fly everywhere
    IEnumerator SmashEgg(Transform egg, Material shell)
    {
        eggAnimating = true;
        yield return Ease(0.06f, k => PoseEggOverRim(egg, Mathf.Lerp(0.9f, -0.2f, k)));
        Vector3 at = EggCentre(egg);
        Destroy(egg.gameObject);
        BreakfastFx.Shatter(shell, Yolk, at, eggWidth);
        eggAnimating = false;
    }

    // Hold E: the carton tips over the bowl and milk pours while the bar fills. Let go in the
    // green. Too little: pour some more. Too much: the mixture is ruined and has to be tipped out.
    void PourMilk(GameObject carton)
    {
        if (bowlRuined)
        {
            Say("Tip the bowl out first (press E on it with empty hands).", 2f);
            return;
        }

        if (!pouringMilk)
        {
            pouringMilk = true;
            milkCarton = carton != null ? carton.transform : null;
            if (milkCarton != null)
            {
                cartonLocalPos = milkCarton.localPosition;
                cartonLocalRot = milkCarton.localRotation;
            }
            cartonTilt = 0f;
        }
        lastMilkFrame = Time.frameCount;

        // Tip the carton over, then pour
        cartonTilt = Mathf.MoveTowards(cartonTilt, 1f, Time.deltaTime / 0.3f);
        Vector3 spout = PoseCarton(cartonTilt);
        bool flowing = cartonTilt >= 1f;
        ShowMilkStream(flowing, spout);

        if (flowing) milk += Time.deltaTime / secondsToFillMilkBar;
        Bowl()?.Show(true, Color.Lerp(Yolk, new Color(1f, 0.95f, 0.8f), Mathf.Clamp01(milk) * 0.8f));
        if (hud != null) hud.ShowTiming("Let go of E in the green", Mathf.Clamp01(milk),
                                        milkTarget - milkTolerance, milkTarget + milkTolerance);

        if (milk >= 1f) StoppedPouringMilk();    // overflowing
    }

    // Puts the carton over the bowl, tipped by 'tilt' (0 upright, 1 pouring). Returns the spout position.
    Vector3 PoseCarton(float tilt)
    {
        if (milkCarton == null || !BowlShape(out Vector3 centre, out float rim, out float top, out _)) return Vector3.zero;

        Vector3 toPlayer = TowardPlayer(centre);
        Vector3 side = Vector3.Cross(Vector3.up, toPlayer).normalized;

        // The top of the carton, in its own space (from its box collider, which is off while carried)
        BoxCollider box = milkCarton.GetComponent<BoxCollider>();
        Vector3 topLocal = box != null ? box.center + Vector3.up * box.size.y * 0.5f : Vector3.up;

        milkCarton.rotation = Quaternion.AngleAxis(-115f * tilt, side) * Quaternion.LookRotation(toPlayer);
        Vector3 spoutTarget = centre + toPlayer * rim * 0.35f + Vector3.up * rim * Mathf.Lerp(1.6f, 0.9f, tilt);
        milkCarton.position += spoutTarget - milkCarton.TransformPoint(topLocal);
        return spoutTarget;
    }

    // A white stream from the spout down into the bowl
    void ShowMilkStream(bool show, Vector3 spout)
    {
        if (!show)
        {
            if (milkStream != null) milkStream.gameObject.SetActive(false);
            return;
        }

        if (milkStream == null)
        {
            GameObject stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stream.name = "MilkStream";
            Destroy(stream.GetComponent<Collider>());
            stream.layer = 2;   // Ignore Raycast
            var r = stream.GetComponent<Renderer>();
            Renderer carton = milkCarton != null ? milkCarton.GetComponentInChildren<Renderer>() : null;
            if (carton != null) r.sharedMaterial = carton.sharedMaterial;
            r.material.color = new Color(0.98f, 0.98f, 0.96f);
            milkStream = stream.transform;
        }

        BowlShape(out _, out float rim, out _, out float bottom);
        BreakfastItem bowl = Bowl();
        float surface = bowl != null && bowl.contents != null ? bowl.contents.transform.position.y : bottom;
        float length = Mathf.Max(0.01f, spout.y - surface);
        float width = rim * 0.07f * (1f + 0.15f * Mathf.Sin(Time.time * 40f));   // a little wobble

        milkStream.gameObject.SetActive(true);
        milkStream.rotation = Quaternion.identity;
        milkStream.position = new Vector3(spout.x, surface + length * 0.5f, spout.z);
        milkStream.localScale = new Vector3(width, length * 0.5f, width);
    }

    // Let go of E (or looked away): the carton goes back to the hand and the amount is judged
    void StoppedPouringMilk()
    {
        pouringMilk = false;
        ShowMilkStream(false, Vector3.zero);
        if (milkCarton != null)
        {
            milkCarton.localPosition = cartonLocalPos;
            milkCarton.localRotation = cartonLocalRot;
        }
        milkCarton = null;

        if (milk < 0.03f) return;
        if (milk < milkTarget - milkTolerance)
        {
            Say("A bit more milk.", 1.8f);
        }
        else if (milk <= milkTarget + milkTolerance)
        {
            Advance(Step.Whisk, "Just right! Now whisk it.");
        }
        else
        {
            bowlRuined = true;
            Bowl()?.Show(true, new Color(1f, 0.97f, 0.9f));
            Say("Way too much milk, it's soup! Tip the bowl out (E on it with empty hands) and start again.", 4f);
        }
    }

    // Too much milk: empty the bowl and go back to cracking eggs
    void TipOutBowl()
    {
        bowlRuined = false;
        Bowl()?.Show(false, Yolk);
        ResetHands();
        eggsCracked = 0;
        milk = whiskDegrees = 0f;
        step = Step.CrackEggs;
        Say("Bowl's empty. Crack 2 more eggs.", 3f);
    }

    // While E is held the camera stops and the mouse whisks: the whisk goes into the bowl
    // and its head follows the mouse round. Each full circle counts.
    void DoWhisk(GameObject whisk)
    {
        if (!whisking)
        {
            FreezeLook(true);
            StartWhiskPose(whisk);
        }
        whisking = true;
        lastWhiskFrame = Time.frameCount;

        Vector2 move = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        if (move.sqrMagnitude > 0.0025f)
        {
            Vector2 dir = move.normalized;
            if (lastMouseDir != Vector2.zero)
            {
                float turn = Vector2.SignedAngle(lastMouseDir, dir);
                if (Mathf.Abs(turn) < 100f)     // going round, not just back and forth
                {
                    whiskDegrees += Mathf.Abs(turn);
                    whiskCircleAngle += turn;
                }
            }
            lastMouseDir = dir;
        }
        PoseWhisk();

        float progress = whiskDegrees / (360f * whiskCircles);
        Bowl()?.Show(true, Color.Lerp(Yolk, Mixed, progress));
        if (hud != null) hud.ShowProgress("Move the mouse in circles", progress);

        if (progress >= 1f)
        {
            StopWhisking();
            Advance(Step.HeatPan, "Smooth! Put the pan on the stove and turn it on.");
        }
    }

    void StartWhiskPose(GameObject whisk)
    {
        whiskTool = whisk != null ? whisk.transform : null;
        if (whiskTool == null) return;
        whiskLocalPos = whiskTool.localPosition;
        whiskLocalRot = whiskTool.localRotation;

        // Where the wires are, in the whisk's own space
        Transform wires = whiskTool.Find("Wires");
        Renderer r = wires != null ? wires.GetComponent<Renderer>() : whiskTool.GetComponentInChildren<Renderer>();
        Vector3 head = r != null ? r.bounds.center : whiskTool.position;
        whiskHeadLocal = whiskTool.InverseTransformPoint(head);
    }

    // Head going round inside the bowl, handle leaning back towards the player
    void PoseWhisk()
    {
        if (whiskTool == null || !BowlShape(out Vector3 centre, out float rim, out float top, out float bottom)) return;

        Vector3 toPlayer = TowardPlayer(centre);
        Vector3 side = Vector3.Cross(Vector3.up, toPlayer).normalized;
        float a = whiskCircleAngle * Mathf.Deg2Rad;
        Vector3 head = new Vector3(centre.x, Mathf.Lerp(bottom, top, 0.45f), centre.z)
                     + (side * Mathf.Cos(a) + toPlayer * Mathf.Sin(a)) * rim * 0.4f;
        Vector3 handle = centre + Vector3.up * rim * 2.2f + toPlayer * rim * 0.9f;

        Vector3 along = (head - handle).normalized;     // the whisk's +X points from handle to head
        whiskTool.rotation = Quaternion.AngleAxis(whiskCircleAngle * 2f, along) *
                             Quaternion.LookRotation(along, toPlayer) * Quaternion.Euler(0f, -90f, 0f);
        whiskTool.position += head - whiskTool.TransformPoint(whiskHeadLocal);
    }

    void StopWhisking()
    {
        whisking = false;
        lastMouseDir = Vector2.zero;
        FreezeLook(false);
        if (whiskTool != null)
        {
            whiskTool.localPosition = whiskLocalPos;
            whiskTool.localRotation = whiskLocalRot;
        }
        whiskTool = null;
    }

    // Stops the camera turning (and the player walking) while the mouse is used to whisk
    void FreezeLook(bool freeze)
    {
        if (freeze)
        {
            frozenController = FindFirstObjectByType<FirstPersonController>();
            frozenLook = FindFirstObjectByType<PlayerLook>();
            controllerWasOn = frozenController != null && frozenController.enabled;
            lookWasOn = frozenLook != null && frozenLook.enabled;
            if (frozenController != null) frozenController.enabled = false;
            if (frozenLook != null) frozenLook.enabled = false;
        }
        else
        {
            if (frozenController != null) frozenController.enabled = controllerWasOn;
            if (frozenLook != null) frozenLook.enabled = lookWasOn;
            frozenController = null;
            frozenLook = null;
        }
    }

    void ScrapeOut()
    {
        ResetHands();
        Pan()?.Show(false, Burnt);
        Bowl()?.Show(false, Yolk);
        eggsCracked = 0;
        milk = doneness = overcook = whiskDegrees = 0f;
        bowlRuined = false;
        CancelCrack();
        burnt = cookedSaid = burningSaid = false;
        step = Step.CrackEggs;
        Say("Start again: crack 2 more eggs into the bowl.", 3f);
    }

    void Eat()
    {
        if (!plateOnCounter || !glassOnCounter)
        {
            Say("Put the plate and the juice on the counter first.", 2.5f);
            return;
        }

        Item(BreakfastItem.Role.Plate)?.Show(false, Cooked);
        Item(BreakfastItem.Role.Glass)?.SetFill(0f, Juice);
        step = Step.Done;
        RefreshCard();
        Say("Delicious! Breakfast done.", 3f);

        if (TaskManager.Instance != null)
        {
            TaskManager.Instance.Complete(taskId);
        }
        AnalyticsManager.CompleteTask(taskId);
        StartCoroutine(HideCardLater());
    }

    IEnumerator HideCardLater()
    {
        yield return new WaitForSeconds(4f);
        if (hud != null) hud.SetCardVisible(false);
    }

    void ToggleStove()
    {
        stoveOn = !stoveOn;
        BreakfastItem knob = Item(BreakfastItem.Role.StoveKnob);
        if (knob != null && knob.turnPart != null)
            knob.turnPart.Rotate(0f, 0f, stoveOn ? -90f : 90f, Space.Self);
        Item(BreakfastItem.Role.Burner)?.SetGlow(stoveOn ? BurnerOn : BurnerOff, stoveOn ? 3f : 0f);
        Say(stoveOn ? "Stove on." : "Stove off.", 1f);
    }

    void Advance(Step next, string message)
    {
        step = next;
        Say(message, 2.8f);
    }

    BreakfastItem Bowl() => Item(BreakfastItem.Role.Bowl);
    BreakfastItem Pan() => Item(BreakfastItem.Role.Pan);

    // ---------- Every frame ----------

    void Update()
    {
        if (step == Step.NotStarted || step == Step.Done) return;

        CountCounter();
        UpdatePan();

        UpdateHands();
        if (crackActive && Time.frameCount > lastCrackFrame + 1) CancelCrack();
        if (pouringMilk && Time.frameCount > lastMilkFrame + 1) StoppedPouringMilk();
        if (whisking && Time.frameCount > lastWhiskFrame + 1) StopWhisking();
        if (Time.time >= nextStockCheck) KeepStock();

        if (step == Step.Gather &&
            eggsOnCounter >= eggsNeeded && milkOnCounter && orangesOnCounter >= orangesNeeded)
            Advance(Step.CrackEggs, "Got everything. Now crack the eggs into the bowl.");

        RefreshCard();
    }

    bool PanOnBurner()
    {
        BreakfastItem pan = Pan(), burner = Item(BreakfastItem.Role.Burner);
        if (pan == null || burner == null) return false;

        Vector3 d = pan.transform.position - burner.transform.position;
        float up = d.y;
        d.y = 0f;
        return d.magnitude < burner.radius && up > -burner.radius * 0.5f && up < burner.radius;
    }

    void UpdatePan()
    {
        bool heating = stoveOn && PanOnBurner();
        panHeat = Mathf.MoveTowards(panHeat, heating ? 1f : 0f,
                                    Time.deltaTime / (heating ? heatUpTime : coolDownTime));

        if (step == Step.HeatPan && panHeat >= 1f)
            Advance(Step.PourEggs, "The pan is hot. Pour in the eggs.");

        UpdateCooking();
    }

    // Remembers where the eggs and oranges start (in the fridge) and keeps a hidden copy of each
    void RememberStock()
    {
        foreach (Ingredient ing in FindObjectsByType<Ingredient>(FindObjectsSortMode.None))
        {
            if (!homes.ContainsKey(ing.kind)) homes[ing.kind] = new List<Pose>();
            homes[ing.kind].Add(new Pose(ing.transform.position, ing.transform.rotation));
            homeParents[ing.kind] = ing.transform.parent;

            if (!spareTemplates.ContainsKey(ing.kind))
            {
                GameObject copy = Instantiate(ing.gameObject);
                copy.name = ing.gameObject.name;
                copy.SetActive(false);
                spareTemplates[ing.kind] = copy;
            }
        }
    }

    // If eggs or oranges got smashed or wasted and there aren't enough left, a new one
    // appears in the fridge where they started
    void KeepStock()
    {
        nextStockCheck = Time.time + 1f;

        int eggsWanted = step <= Step.CrackEggs ? eggsNeeded - eggsCracked : 0;
        int orangesWanted = 0;
        if (step <= Step.SqueezeOranges) orangesWanted = Mathf.Max(0, orangesNeeded - orangesSqueezed);
        else if (step == Step.PourJuice && juice + glassFill < 0.85f) orangesWanted = 1;

        Restock(Ingredient.Kind.Egg, eggsWanted, "There's another egg in the fridge.");
        Restock(Ingredient.Kind.Orange, orangesWanted, "There's another orange in the fridge.");
    }

    void Restock(Ingredient.Kind kind, int wanted, string message)
    {
        if (wanted <= 0 || !spareTemplates.ContainsKey(kind) || !homes.ContainsKey(kind)) return;

        int have = 0;
        foreach (Ingredient ing in FindObjectsByType<Ingredient>(FindObjectsSortMode.None))
            if (ing.kind == kind) have++;

        bool added = false;
        List<Pose> spots = homes[kind];
        while (have < wanted && spots.Count > 0)
        {
            Pose home = spots[restockIndex++ % spots.Count];
            GameObject spare = Instantiate(spareTemplates[kind], home.position, home.rotation, homeParents[kind]);
            spare.name = spareTemplates[kind].name;
            spare.SetActive(true);
            have++;
            added = true;
        }
        if (added) Say(message, 2.5f);
    }

    // What's resting on the counter: anything whose base is inside the Counter Area box,
    // seen from above, and not far below or above it. Carried things don't count.
    void CountCounter()
    {
        eggsOnCounter = orangesOnCounter = 0;
        milkOnCounter = plateOnCounter = glassOnCounter = false;

        foreach (Ingredient ingredient in FindObjectsByType<Ingredient>(FindObjectsSortMode.None))
        {
            if (!OnCounter(ingredient)) continue;
            if (ingredient.kind == Ingredient.Kind.Egg) eggsOnCounter++;
            else if (ingredient.kind == Ingredient.Kind.Orange) orangesOnCounter++;
            else milkOnCounter = true;
        }

        plateOnCounter = OnCounter(Item(BreakfastItem.Role.Plate));
        glassOnCounter = OnCounter(Item(BreakfastItem.Role.Glass));
    }

    bool OnCounter(Component thing)
    {
        if (thing == null) return false;
        Collider col = thing.GetComponent<Collider>();
        if (col != null && !col.enabled) return false;     // in the player's hand

        Transform t = counterArea.transform;
        Vector3 base_ = col != null ? new Vector3(col.bounds.center.x, col.bounds.min.y, col.bounds.center.z)
                                    : thing.transform.position;

        // Inside the box's outline seen from above?
        Vector3 local = t.InverseTransformPoint(base_) - counterArea.center;
        Vector3 half = counterArea.size * 0.5f;
        if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.z) > half.z) return false;

        // Roughly at counter height (some slack in case the box sits a little high or low)
        Bounds area = counterArea.bounds;
        float slack = Mathf.Max(area.size.y, 1f);
        return base_.y >= area.min.y - slack && base_.y <= area.max.y + slack * 0.5f;
    }

    // ---------- Recipe card ----------

    void RefreshCard()
    {
        if (hud == null) return;

        var sb = new StringBuilder();

        // Ingredients: crossed off once they're on the counter
        bool gathered = step > Step.Gather;
        sb.Append("<b>Ingredients</b>\n");
        IngredientLine(sb, "2 eggs", gathered || eggsOnCounter >= eggsNeeded,
                   gathered ? null : Mathf.Min(eggsOnCounter, eggsNeeded) + "/" + eggsNeeded);
        IngredientLine(sb, "Milk", gathered || milkOnCounter, null);
        IngredientLine(sb, "2 oranges", gathered || orangesOnCounter >= orangesNeeded,
                   gathered ? null : Mathf.Min(orangesOnCounter, orangesNeeded) + "/" + orangesNeeded);
        sb.Append("<size=85%><color=#2A2A44B0>On the counter: bowl, whisk, pan, spatula, plate, juicer, glass</color></size>\n\n");

        sb.Append("<b>Steps</b>\n");
        for (int i = 1; i < StepTexts.Length; i++)
        {
            var s = (Step)i;
            string line = i + ". " + StepTexts[i];

            if (s < step)
            {
                sb.Append("<color=#2A2A4470><s>").Append(line).Append("</s></color>");
            }
            else if (s == step)
            {
                sb.Append("<color=#B5452F><b>").Append(line).Append("</b></color>");
                string detail = Detail(s);
                if (detail != null) sb.Append("\n    <size=85%><color=#B5452F>").Append(detail).Append("</color></size>");
            }
            else
            {
                sb.Append("<color=#2A2A44B0>").Append(line).Append("</color>");
            }
            if (i < StepTexts.Length - 1) sb.Append('\n');
        }
        hud.SetSteps(sb.ToString());
    }

    static void IngredientLine(StringBuilder sb, string name, bool have, string count)
    {
        if (have) sb.Append("<color=#2A2A4470><s>- ").Append(name).Append("</s></color>\n");
        else
        {
            sb.Append("<color=#2A2A44>- ").Append(name);
            if (count != null) sb.Append("  <color=#B5452F>(").Append(count).Append(" on counter)</color>");
            sb.Append("</color>\n");
        }
    }

    static string Pct(float f) => Mathf.RoundToInt(Mathf.Clamp01(f) * 100f) + "%";

    string Detail(Step s)
    {
        switch (s)
        {
            case Step.Gather:
                return "Open the fridge, carry each one over and put it down on the counter";
            case Step.CrackEggs:
                return "Hold an egg, aim at the bowl, press E, then E again in the green · " + eggsCracked + "/" + eggsNeeded;
            case Step.AddMilk:
                if (bowlRuined) return "Too much milk! Press E on the bowl with empty hands to tip it out";
                return "Hold the milk, aim at the bowl, hold E and let go in the green";
            case Step.Whisk:
                return "Hold the whisk, aim at the bowl, hold E and move the mouse in circles · " +
                       Pct(whiskDegrees / (360f * whiskCircles));
            case Step.HeatPan:
                return "Pan on stove: " + (PanOnBurner() ? "yes" : "no") + " · Stove: " + (stoveOn ? "on" : "off") +
                       " · Heat " + Pct(panHeat);
            case Step.PourEggs:
                return "Hold the bowl, aim at the pan, hold E and steer the stream to cover the pan · " + Pct(Coverage / evenCoverage);
            case Step.Cook:
                if (burnt) return "Burnt! Press E on the pan to scrape it out";
                if (!flipped && spotsPushed < spotsToPush)
                    return "Hold the spatula on the pan, hold E and push the runny spots · " + spotsPushed + "/" + spotsToPush +
                           " · Scorched " + scorchCount + "/" + scorchesToBurn;
                if (!flipped) return "Hold E with the spatula and flick the mouse up to flip it · Bottom " + Pct(doneness / 0.6f);
                return "Other side " + Pct(side2) + " · Then turn the stove off (it's " + (stoveOn ? "on" : "off") + ")";
            case Step.Plate:
                return "Hold the pan, aim at the plate, hold E and line it up as it tips";
            case Step.SqueezeOranges:
                return "Hold an orange, aim at the juicer, hold E and twist the mouse left and right · " + orangesSqueezed + "/" + orangesNeeded;
            case Step.PourJuice:
                return "Hold the juicer, aim at the glass, hold E, mouse up/down to tip · fill to the line";
            case Step.Eat:
                return "Plate and glass on the counter, then E on the plate";
        }
        return null;
    }
}
