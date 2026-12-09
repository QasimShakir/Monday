using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The hands-on parts after whisking (the rest of BreakfastGame is in BreakfastGame.cs).
// Each one lasts while E is held; the camera stops and the mouse moves your hands:
//   Pour the eggs   - the bowl tips over the pan; steer the stream to cover the whole pan
//   Spatula         - push the runny spots before they scorch, then flick the mouse up to flip it
//   Onto the plate  - line the pan up over the plate while it tips; the omelette slides off
//   Squeeze oranges - press the orange on the juicer and twist the mouse left and right
//   Pour the juice  - tip the juicer with the mouse (up/down) and fill the glass to the line
public partial class BreakfastGame
{
    [Header("Hands-on: general")]
    [Tooltip("How fast your hands follow the mouse while pouring, pushing and lining up.")]
    public float handMouseSpeed = 0.05f;

    [Header("Hands-on: eggs into the pan")]
    [Tooltip("Seconds of pouring until the bowl is empty.")]
    public float eggPourSeconds = 5f;
    [Tooltip("Share of the pan that has to be covered for a nice even omelette.")]
    public float evenCoverage = 0.8f;

    [Header("Hands-on: spatula")]
    public int spotsToPush = 5;
    [Tooltip("Seconds a runny spot can sit before it scorches.")]
    public float spotScorchSeconds = 7f;
    [Tooltip("Scorched spots before the whole omelette is burnt.")]
    public int scorchesToBurn = 3;
    [Tooltip("How fast the mouse has to flick up to flip the omelette.")]
    public float flipFlick = 4f;

    [Header("Hands-on: onto the plate")]
    [Tooltip("Seconds the pan takes to tip far enough for the omelette to slide off.")]
    public float slideTiltSeconds = 1.8f;

    [Header("Hands-on: juice")]
    public int twistsPerOrange = 6;
    [Tooltip("A twist quicker than this (seconds) is too rough and sprays juice out.")]
    public float roughTwistSeconds = 0.12f;
    [Tooltip("Juice per second into the glass with the juicer fully tipped (1 = a full glass).")]
    public float juicePourRate = 0.45f;
    [Tooltip("The fill line on the glass (share of the glass).")]
    public float fillLine = 0.85f;

    enum Hold { None, PourEggs, Spatula, Slide, Squeeze, PourJuice }

    Hold hold;
    int holdFrame = -10;
    Transform posed;
    Vector3 posedPos, posedScale;
    Quaternion posedRot;
    Vector2 aim;            // where your hands are over the target, in target radii
    float tip;              // how far the carried thing is tipped, 0-1
    Transform stream, ring;
    readonly List<Transform> drops = new List<Transform>();

    // Eggs into the pan
    const int Grid = 12;
    readonly bool[] covered = new bool[Grid * Grid];
    int coveredCells, panCells;
    float bowlLeft = 1f, nextBlob;
    Vector3 lastBlobAt;
    readonly List<Transform> blobs = new List<Transform>();
    readonly List<float> blobAge = new List<float>();
    readonly List<float> blobSize = new List<float>();

    // Spatula
    class Spot { public Transform t; public float age, fade, size; public bool pushed; }
    readonly List<Spot> spots = new List<Spot>();
    readonly List<Transform> scorches = new List<Transform>();
    int spotsPushed, scorchCount;
    bool flipped, flipping;
    float side2, nextSpot, nextHint;

    // Plate
    bool sliding;

    // Oranges
    GameObject squeezing;
    int twists;
    float twistDir, twistTravel, lastTwist, orangeYaw;

    float Coverage => panCells > 0 ? (float)coveredCells / panCells : 0f;

    // ---------- Holding E ----------

    // Starts (or keeps going) a hands-on action that lasts while E is held. True on the first frame.
    bool Holding(Hold kind, GameObject tool)
    {
        bool first = hold != kind;
        if (first)
        {
            if (hold != Hold.None) EndHold();
            hold = kind;
            FreezeLook(true);
            posed = tool != null ? tool.transform : null;
            if (posed != null)
            {
                posedPos = posed.localPosition;
                posedRot = posed.localRotation;
                posedScale = posed.localScale;
            }
            aim = Vector2.zero;
            tip = 0f;
        }
        holdFrame = Time.frameCount;
        return first;
    }

    // Let go of E (or looked away): everything goes back to the hand
    void EndHold()
    {
        Hold was = hold;
        hold = Hold.None;
        FreezeLook(false);
        HideStream();
        ShowRing(false, Vector3.zero, 0f);
        if (posed != null)
        {
            posed.localPosition = posedPos;
            posed.localRotation = posedRot;
            posed.localScale = posedScale;
        }
        posed = null;

        switch (was)
        {
            case Hold.PourEggs: EggPourStopped(); break;
            case Hold.Slide: SlideStopped(); break;
            case Hold.PourJuice: JuicePourStopped(); break;
        }
    }

    void UpdateHands()
    {
        if (hold != Hold.None && Time.frameCount > holdFrame + 1) EndHold();
        UpdateBlobs();
    }

    static Vector2 Mouse() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));

    static Vector3 RightOf(Vector3 toPlayer) => Vector3.Cross(toPlayer, Vector3.up).normalized;

    void MoveAim(float limit)
    {
        aim += Mouse() * handMouseSpeed;
        if (aim.magnitude > limit) aim = aim.normalized * limit;
    }

    // A point over 'centre': mouse right = right, mouse up = away from the player
    Vector3 AimPoint(Vector3 centre, float radius, Vector3 toPlayer)
    {
        return centre + (RightOf(toPlayer) * aim.x - toPlayer * aim.y) * radius;
    }

    // Size and place of an item's main body (not its contents)
    static bool BodyShape(BreakfastItem item, out Vector3 topCentre, out float radius, out float top, out float bottom)
    {
        topCentre = Vector3.zero; radius = top = bottom = 0f;
        if (item == null) return false;

        Transform body = item.transform.Find("Body");
        if (body == null) body = item.transform.Find("Dish");
        Renderer r = body != null ? body.GetComponent<Renderer>() : item.GetComponentInChildren<Renderer>();
        if (r == null) return false;

        Bounds b = r.bounds;
        topCentre = new Vector3(b.center.x, b.max.y, b.center.z);
        radius = Mathf.Min(b.extents.x, b.extents.z);
        top = b.max.y;
        bottom = b.min.y;
        return true;
    }

    // A point of the carried thing's box collider, in its own space (x/y/z from -1 to 1)
    static Vector3 BoxPoint(Transform t, Vector3 corner)
    {
        BoxCollider box = t.GetComponent<BoxCollider>();
        if (box == null) return Vector3.zero;
        return box.center + Vector3.Scale(box.size * 0.5f, corner);
    }

    // Turns the carried thing to 'rotation' and moves it so its 'localPoint' is at 'worldPoint'
    static void PlaceBy(Transform t, Quaternion rotation, Vector3 localPoint, Vector3 worldPoint)
    {
        t.rotation = rotation;
        t.position += worldPoint - t.TransformPoint(localPoint);
    }

    static float SurfaceY(BreakfastItem item, float fallback)
    {
        return item != null && item.contents != null ? item.contents.transform.position.y : fallback;
    }

    // ---------- Streams, drops and rings ----------

    void ShowStream(Vector3 from, Vector3 to, float width, Color color)
    {
        if (stream == null)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            s.name = "PourStream";
            Destroy(s.GetComponent<Collider>());
            s.layer = 2;
            stream = s.transform;
        }
        Vector3 d = to - from;
        if (d.sqrMagnitude < 0.0001f) { HideStream(); return; }
        width *= 1f + 0.12f * Mathf.Sin(Time.time * 45f);
        stream.gameObject.SetActive(true);
        stream.position = from + d * 0.5f;
        stream.rotation = Quaternion.FromToRotation(Vector3.up, d);
        stream.localScale = new Vector3(width, d.magnitude * 0.5f, width);
        stream.GetComponent<Renderer>().material.color = color;
    }

    void HideStream()
    {
        if (stream != null) stream.gameObject.SetActive(false);
    }

    // A drop that falls (and bounces off nothing) until it reaches floorY
    void Drop(Vector3 from, Vector3 velocity, float size, Color color, float floorY)
    {
        StartCoroutine(Falling(BreakfastFx.Yolk(null, color, from, Vector3.one * size), velocity, floorY));
    }

    IEnumerator Falling(Transform drop, Vector3 v, float floorY)
    {
        for (float t = 0f; t < 2f && drop != null && drop.position.y > floorY; t += Time.deltaTime)
        {
            v += Physics.gravity * Time.deltaTime;
            drop.position += v * Time.deltaTime;
            yield return null;
        }
        if (drop != null) Destroy(drop.gameObject);
    }

    // A thin flat ring: the fill line on the glass, or where the omelette will land
    void ShowRing(bool show, Vector3 at, float diameter, float alpha = 0.8f)
    {
        if (!show)
        {
            if (ring != null) ring.gameObject.SetActive(false);
            return;
        }
        if (ring == null)
        {
            var go = new GameObject("BreakfastRing", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = BreakfastFx.RingMesh(0.43f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.material = new Material(Shader.Find("Sprites/Default"));
            ring = go.transform;
        }
        ring.gameObject.SetActive(true);
        ring.SetPositionAndRotation(at, Quaternion.identity);
        ring.localScale = new Vector3(diameter, 1f, diameter);
        ring.GetComponent<Renderer>().material.color = new Color(1f, 1f, 1f, alpha);
    }

    // ---------- 1. Eggs into the pan: steer the stream to cover the pan ----------

    void PourEggs(GameObject bowlObject, bool pressed)
    {
        if (panHeat < 0.7f)
        {
            if (pressed) Say("The pan isn't hot yet. Put it on the stove and turn it on.", 2.2f);
            return;
        }

        BreakfastItem pan = Pan();
        if (!BodyShape(pan, out Vector3 panTop, out float panRadius, out _, out float panBottom)) return;
        if (Holding(Hold.PourEggs, bowlObject))
        {
            if (panCells == 0) ResetCoverage();
            Bowl()?.Show(false, Mixed);
            Say("Move the mouse to spread it over the whole pan!", 2.5f);
        }

        Vector3 toPlayer = TowardPlayer(panTop);
        float inner = panRadius * 0.82f;
        float floorY = SurfaceY(pan, panBottom);
        MoveAim(0.85f);
        Vector3 pourPoint = AimPoint(new Vector3(panTop.x, floorY, panTop.z), inner, toPlayer);

        // The bowl tipped forward over the pour point, its rim above it
        tip = Mathf.MoveTowards(tip, 1f, Time.deltaTime / 0.35f);
        Vector3 lip = pourPoint + Vector3.up * panRadius * 0.9f;
        if (posed != null)
            PlaceBy(posed, Quaternion.LookRotation(-toPlayer) * Quaternion.Euler(105f * tip, 0f, 0f),
                    BoxPoint(posed, new Vector3(0f, 1f, 0.95f)), lip);

        if (tip < 1f) return;

        bowlLeft -= Time.deltaTime / eggPourSeconds;
        ShowStream(lip, pourPoint, panRadius * 0.12f * Mathf.Clamp01(bowlLeft * 3f), Mixed);

        // Egg spreads where it lands
        Cover(aim, 0.33f);
        if (Time.time >= nextBlob || (pourPoint - lastBlobAt).sqrMagnitude > inner * inner * 0.04f)
        {
            SpawnBlob(pan, pourPoint, inner * Random.Range(0.55f, 0.75f));
            nextBlob = Time.time + 0.12f;
            lastBlobAt = pourPoint;
        }

        if (hud != null) hud.ShowProgress("Move the mouse to cover the whole pan", Coverage / evenCoverage);
        if (bowlLeft <= 0f) EndHold();
    }

    void ResetCoverage()
    {
        panCells = coveredCells = 0;
        for (int i = 0; i < Grid; i++)
            for (int j = 0; j < Grid; j++)
            {
                Vector2 c = CellCentre(i, j);
                covered[i * Grid + j] = c.sqrMagnitude > 1f;   // outside the pan counts as done
                if (c.sqrMagnitude <= 1f) panCells++;
            }
    }

    static Vector2 CellCentre(int i, int j) => new Vector2((i + 0.5f) / Grid * 2f - 1f, (j + 0.5f) / Grid * 2f - 1f);

    void Cover(Vector2 at, float brush)
    {
        for (int i = 0; i < Grid; i++)
            for (int j = 0; j < Grid; j++)
            {
                int k = i * Grid + j;
                if (covered[k] || (CellCentre(i, j) - at).magnitude > brush) continue;
                covered[k] = true;
                coveredCells++;
            }
    }

    void SpawnBlob(BreakfastItem pan, Vector3 at, float diameter)
    {
        GameObject blob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        blob.name = "EggBlob";
        Destroy(blob.GetComponent<Collider>());
        blob.layer = 2;
        blob.transform.SetParent(pan.transform, true);
        blob.transform.position = at + Vector3.up * (0.002f + blobs.Count * 0.0004f);
        blob.transform.localScale = Vector3.zero;
        Renderer r = blob.GetComponent<Renderer>();
        if (pan.contents != null) r.sharedMaterial = pan.contents.sharedMaterial;
        r.material.color = Color.Lerp(Mixed, Yolk, Random.Range(0f, 0.25f));

        blobs.Add(blob.transform);
        blobAge.Add(0f);
        blobSize.Add(diameter);
    }

    // Blobs spread out over a moment after they land
    void UpdateBlobs()
    {
        for (int i = 0; i < blobs.Count; i++)
        {
            if (blobs[i] == null) continue;
            blobAge[i] += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(blobAge[i] / 0.5f), 3f);
            float d = blobSize[i] * k;
            blobs[i].localScale = new Vector3(d, blobSize[i] * 0.03f, d);
        }
    }

    void ClearBlobs()
    {
        foreach (Transform b in blobs) if (b != null) Destroy(b.gameObject);
        blobs.Clear(); blobAge.Clear(); blobSize.Clear();
    }

    void EggPourStopped()
    {
        if (bowlLeft > 0f)
        {
            Bowl()?.Show(true, Mixed);
            if (bowlLeft < 0.98f) Say("Keep pouring, there's more in the bowl.", 2f);
            return;
        }

        ClearBlobs();
        Pan()?.Show(true, Mixed);
        bool even = Coverage >= evenCoverage;
        Advance(Step.Cook, even ? "Nice and even! Now get the spatula." : "A bit thin in places, but it'll do. Get the spatula.");
        nextSpot = Time.time + 1.5f;
    }

    // ---------- 2. Cooking: push the runny spots, then flip ----------

    void UpdateCooking()
    {
        if (step != Step.Cook || burnt) return;
        bool hot = panHeat > 0.5f;

        if (!flipped)
        {
            if (hot) doneness = Mathf.Min(1f, doneness + Time.deltaTime / cookTime);
            if (hot && !flipping && spotsPushed + LiveSpots() < spotsToPush && Time.time >= nextSpot)
            {
                SpawnSpot();
                nextSpot = Time.time + Random.Range(1.3f, 2.4f);
            }
        }
        else if (!flipping && hot)
        {
            if (side2 < 1f)
            {
                side2 = Mathf.Min(1f, side2 + Time.deltaTime / (cookTime * 0.5f));
                if (side2 >= 1f) Say("Both sides golden! Turn the stove off.", 3f);
            }
            else
            {
                overcook += Time.deltaTime;
                if (!burningSaid && overcook > secondsUntilBurnt * 0.5f)
                {
                    burningSaid = true;
                    Say("It's starting to burn! Turn the stove off!", 2.5f);
                }
                if (overcook >= secondsUntilBurnt) { Burn("It burnt!"); return; }
            }
        }

        UpdateSpots(hot);

        Color c = flipped ? Color.Lerp(new Color(1f, 0.85f, 0.45f), Cooked, side2)
                          : Color.Lerp(Mixed, new Color(1f, 0.9f, 0.55f), doneness);
        Pan()?.SetColor(Color.Lerp(c, Burnt, overcook / secondsUntilBurnt * 0.6f));

        if (flipped && !flipping && side2 >= 1f && !stoveOn)
        {
            ClearSpots();
            Advance(Step.Plate, "Done! Pick up the pan and slide it onto the plate.");
        }
    }

    int LiveSpots()
    {
        int n = 0;
        foreach (Spot s in spots) if (!s.pushed) n++;
        return n;
    }

    // A wet, runny patch on top of the omelette
    void SpawnSpot()
    {
        BreakfastItem pan = Pan();
        if (pan == null || pan.contents == null || !BodyShape(pan, out Vector3 top, out float radius, out _, out _)) return;

        Vector2 r = Random.insideUnitCircle * radius * 0.55f;
        Vector3 at = new Vector3(top.x + r.x, pan.contents.bounds.max.y + 0.003f, top.z + r.y);
        GameObject spot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spot.name = "RunnySpot";
        Destroy(spot.GetComponent<Collider>());
        spot.layer = 2;
        spot.transform.SetParent(pan.transform, true);
        spot.transform.position = at;
        float d = radius * Random.Range(0.25f, 0.34f);
        spot.transform.localScale = new Vector3(d, d * 0.04f, d);
        Renderer rend = spot.GetComponent<Renderer>();
        rend.sharedMaterial = pan.contents.sharedMaterial;
        rend.material.color = new Color(1f, 0.95f, 0.6f);
        spots.Add(new Spot { t = spot.transform, size = d });
    }

    void UpdateSpots(bool hot)
    {
        for (int i = spots.Count - 1; i >= 0; i--)
        {
            Spot s = spots[i];
            if (s.t == null) { spots.RemoveAt(i); continue; }

            if (s.pushed)
            {
                s.fade += Time.deltaTime / 0.3f;
                s.t.localScale *= 1f - Mathf.Clamp01(s.fade) * 0.25f;
                if (s.fade >= 1f) { Destroy(s.t.gameObject); spots.RemoveAt(i); }
                continue;
            }

            if (hot) s.age += Time.deltaTime;
            float k = s.age / spotScorchSeconds;
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 7f + i);     // bubbling
            s.t.localScale = new Vector3(s.size * pulse, s.size * 0.04f, s.size * pulse);
            s.t.GetComponent<Renderer>().material.color =
                Color.Lerp(new Color(1f, 0.95f, 0.6f), new Color(0.55f, 0.32f, 0.1f), k * k);

            if (k >= 1f)
            {
                // Scorched: stays as a dark mark
                spots.RemoveAt(i);
                s.t.GetComponent<Renderer>().material.color = new Color(0.25f, 0.13f, 0.05f);
                scorches.Add(s.t);
                scorchCount++;
                if (scorchCount >= scorchesToBurn) { Burn("Too many scorched spots, it burnt!"); return; }
                Say("A spot scorched! Push them before they go brown. (" + scorchCount + "/" + scorchesToBurn + ")", 2.5f);
            }
        }
    }

    void ClearSpots()
    {
        foreach (Spot s in spots) if (s.t != null) Destroy(s.t.gameObject);
        foreach (Transform t in scorches) if (t != null) Destroy(t.gameObject);
        spots.Clear();
        scorches.Clear();
    }

    void Burn(string why)
    {
        burnt = true;
        if (hold == Hold.Spatula) EndHold();
        ClearSpots();
        Pan()?.Show(true, Burnt);
        Say(why + " Scrape it out (E on the pan) and start again.", 4f);
    }

    void UseSpatula(GameObject spatula, bool pressed)
    {
        BreakfastItem pan = Pan();
        if (flipping || !BodyShape(pan, out Vector3 top, out float radius, out _, out float bottom)) return;
        Holding(Hold.Spatula, spatula);

        Vector3 toPlayer = TowardPlayer(top);
        float surface = pan.contents != null ? pan.contents.bounds.max.y : bottom;
        MoveAim(0.75f);
        Vector3 tipPoint = AimPoint(new Vector3(top.x, surface + 0.005f, top.z), radius, toPlayer);

        // Blade on the omelette, handle leaning back towards the player
        if (posed != null)
        {
            Vector3 along = (-toPlayer * Mathf.Cos(35f * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(35f * Mathf.Deg2Rad)).normalized;
            PlaceBy(posed, Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, -90f, 0f),
                    BoxPoint(posed, new Vector3(1f, -1f, 0f)), tipPoint);
        }

        // Push any runny spot the blade touches
        foreach (Spot s in spots)
        {
            if (s.pushed || s.t == null) continue;
            Vector3 d = s.t.position - tipPoint;
            d.y = 0f;
            if (d.magnitude > s.t.lossyScale.x * 0.75f) continue;
            s.pushed = true;
            spotsPushed++;
            Say(spotsPushed >= spotsToPush ? "All set!" : "Pushed! (" + spotsPushed + "/" + spotsToPush + ")", 1f);
        }

        if (hud == null) return;
        if (flipped)
        {
            hud.ShowProgress("Cooking the other side...", side2);
            return;
        }
        if (spotsPushed < spotsToPush)
        {
            hud.ShowProgress("Move the mouse to push the runny spots", (float)spotsPushed / spotsToPush);
            return;
        }
        if (doneness < 0.6f)
        {
            hud.ShowProgress("Wait for the bottom to set...", doneness / 0.6f);
            return;
        }

        hud.ShowProgress("Flick the mouse UP to flip it!", 1f);
        float flick = Mouse().y;
        if (flick > flipFlick) StartCoroutine(FlipOmelette(pan, toPlayer));
        else if (flick > flipFlick * 0.35f && Time.time > nextHint)
        {
            Say("Harder! Flick it up!", 1f);
            nextHint = Time.time + 1f;
        }
    }

    IEnumerator FlipOmelette(BreakfastItem pan, Vector3 toPlayer)
    {
        flipping = true;
        if (hold == Hold.Spatula) EndHold();
        Say("Hup!", 0.8f);

        Transform om = pan.contents.transform;
        Vector3 start = om.position;
        Quaternion startRot = om.rotation;
        BodyShape(pan, out _, out float radius, out _, out _);
        Vector3 axis = RightOf(toPlayer);

        yield return Ease(0.6f, k =>
        {
            om.position = start + Vector3.up * radius * 2.2f * 4f * k * (1f - k);
            om.rotation = Quaternion.AngleAxis(180f * k, axis) * startRot;
        });
        om.SetPositionAndRotation(start, startRot);

        flipped = true;
        flipping = false;
        Say("Perfect flip! Let the other side cook, then turn the stove off.", 3f);
    }

    // ---------- 3. Onto the plate: line it up while the pan tips ----------

    void SlideToPlate(GameObject panObject, bool pressed)
    {
        if (sliding) return;
        BreakfastItem plate = Item(BreakfastItem.Role.Plate);
        BreakfastItem pan = Pan();
        if (!BodyShape(plate, out Vector3 plateTop, out float plateRadius, out _, out _)) return;
        if (Holding(Hold.Slide, panObject)) Say("Line the pan up over the plate. It's tipping!", 2f);

        Vector3 toPlayer = TowardPlayer(plateTop);
        MoveAim(1.4f);
        tip = Mathf.MoveTowards(tip, 1f, Time.deltaTime / slideTiltSeconds);

        // Pan lip over the plate, handle towards the player, tipping down
        Vector3 lip = AimPoint(plateTop + Vector3.up * plateRadius * 0.6f, plateRadius, toPlayer);
        if (posed != null)
            PlaceBy(posed, Quaternion.LookRotation(toPlayer) * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, Mathf.Lerp(5f, 40f, tip)),
                    BoxPoint(posed, new Vector3(-1f, 1f, 0f)), lip);

        // The omelette creeps towards the lip as it tips
        if (pan != null && pan.contents != null && posed != null)
        {
            pan.Show(true, Cooked);
            pan.contents.transform.position += posed.TransformDirection(Vector3.left) * plateRadius * 0.45f * tip * tip;
        }

        // Where it would land
        Vector3 landing = new Vector3(lip.x, plateTop.y + 0.003f, lip.z) - toPlayer * plateRadius * 0.2f;
        ShowRing(true, landing, plateRadius * 1.1f, 0.6f);
        if (hud != null) hud.ShowProgress("Move the mouse to line it up over the plate", tip);

        if (tip >= 1f) StartCoroutine(OmeletteOntoPlate(pan, plate, landing, plateTop, plateRadius));
    }

    IEnumerator OmeletteOntoPlate(BreakfastItem pan, BreakfastItem plate, Vector3 landing, Vector3 plateCentre, float plateRadius)
    {
        sliding = true;
        Transform flying = pan != null && pan.contents != null ? BreakfastFx.VisualCopy(pan.contents.gameObject) : null;
        pan?.Show(false, Cooked);
        EndHold();

        Vector3 off = landing - plateCentre;
        off.y = 0f;
        float miss = off.magnitude / plateRadius;
        if (miss > 0.75f) landing = plateCentre + off.normalized * plateRadius * 0.75f + Vector3.up * (landing.y - plateCentre.y);

        if (flying != null)
        {
            Vector3 from = flying.position;
            Quaternion fromRot = flying.rotation;
            yield return Ease(0.4f, k =>
            {
                flying.position = Vector3.Lerp(from, landing, k) + Vector3.up * plateRadius * 0.4f * Mathf.Sin(k * Mathf.PI);
                flying.rotation = Quaternion.Slerp(fromRot, Quaternion.identity, k);
            });
            Destroy(flying.gameObject);
        }

        plate?.ShowAt(Cooked, landing);
        sliding = false;
        string how = miss < 0.35f ? "Perfect landing!" : miss < 0.75f ? "A bit off-centre, but fine." : "Flop! Half of it is hanging off the plate.";
        Advance(Step.SqueezeOranges, how + " Now the orange juice.");
    }

    void SlideStopped()
    {
        if (sliding || step != Step.Plate) return;
        Pan()?.Show(true, Cooked);      // slides back into the middle
        Say("Keep holding E until it slides off.", 1.8f);
    }

    // ---------- 4. Squeezing: twist the orange on the juicer ----------

    void SqueezeOrange(GameObject orange, bool pressed)
    {
        BreakfastItem juicer = Item(BreakfastItem.Role.Juicer);
        if (juicer == null) return;
        if (Holding(Hold.Squeeze, orange) && squeezing != orange)
        {
            squeezing = orange;
            twists = 0;
            twistDir = twistTravel = orangeYaw = 0f;
            lastTwist = Time.time;
        }

        // Top of the juicer's cone and the orange's size
        Vector3 coneTip = juicer.transform.TransformPoint(BoxPoint(juicer.transform, new Vector3(0f, 1f, 0f)));
        MeshFilter peel = orange.GetComponentInChildren<MeshFilter>();
        float radius = peel != null ? peel.sharedMesh.bounds.extents.x * peel.transform.lossyScale.x : 0.2f;
        float press = (float)twists / twistsPerOrange;

        // Twisting: each change of direction after a decent sweep is one twist
        float mx = Mouse().x;
        orangeYaw += mx * 9f;
        if (Mathf.Abs(mx) > 0.02f)
        {
            float dir = Mathf.Sign(mx);
            if (dir != twistDir)
            {
                if (twistTravel > 1.2f) Twist(juicer, coneTip, radius);
                twistDir = dir;
                twistTravel = 0f;
            }
            twistTravel += Mathf.Abs(mx);
        }

        // The orange sits on the cone, squashing down as it's squeezed
        if (posed != null)
        {
            posed.rotation = Quaternion.AngleAxis(orangeYaw, Vector3.up);
            posed.localScale = Vector3.Scale(posedScale, new Vector3(1f + 0.15f * press, 1f - 0.45f * press, 1f + 0.15f * press));
            Renderer r = posed.GetComponentInChildren<Renderer>();
            Vector3 centre = r != null ? r.bounds.center : posed.position;
            posed.position += coneTip + Vector3.up * radius * (0.75f - 0.5f * press) - centre;
        }

        if (hud != null) hud.ShowProgress("Twist: move the mouse left and right", press);
        if (twists >= twistsPerOrange) StartCoroutine(SpentOrange(orange));
    }

    void Twist(BreakfastItem juicer, Vector3 coneTip, float radius)
    {
        float quick = Time.time - lastTwist;
        lastTwist = Time.time;
        twists++;

        float gain = juicePerOrange / twistsPerOrange;
        bool rough = quick < roughTwistSeconds;
        float floor = SurfaceY(juicer, coneTip.y - radius);
        if (rough)
        {
            gain *= 0.4f;
            Say("Too rough! Juice is spraying everywhere.", 1.5f);
            for (int i = 0; i < 5; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                Drop(coneTip, new Vector3(d.x, 0.6f, d.y) * radius * 9f, radius * 0.12f, Juice, floor - radius * 3f);
            }
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized * radius * 0.8f;
                Drop(coneTip + new Vector3(d.x, 0f, d.y), Vector3.zero, radius * 0.1f, Juice, floor);
            }
        }

        juice += gain;
        juicer.SetFill(juice / (juicePerOrange * orangesNeeded), Juice);
    }

    // Squeezed dry: the peel shrinks away
    IEnumerator SpentOrange(GameObject orange)
    {
        Transform peel = BreakfastFx.VisualCopy(orange);
        squeezing = null;
        orangesSqueezed++;
        Destroy(orange);
        EndHold();

        if (step == Step.SqueezeOranges && orangesSqueezed >= orangesNeeded)
            Advance(Step.PourJuice, "Squeezed dry! Now pour it into the glass.");
        else
            Say("Squeezed dry! (" + orangesSqueezed + "/" + orangesNeeded + ")", 2f);

        Vector3 s = peel.localScale;
        yield return Ease(0.35f, k => peel.localScale = s * (1f - k));
        Destroy(peel.gameObject);
    }

    // ---------- 5. Pouring the juice: tip it with the mouse, fill to the line ----------

    void PourJuiceByHand(GameObject juicerObject, bool pressed)
    {
        if (juice <= 0.001f && glassFill < fillLine)
        {
            if (pressed) Say("The juicer is empty. Squeeze another orange.", 2f);
            return;
        }

        BreakfastItem glass = Item(BreakfastItem.Role.Glass);
        BreakfastItem juicer = Item(BreakfastItem.Role.Juicer);
        if (!BodyShape(glass, out Vector3 glassTop, out float glassRadius, out float top, out float bottom)) return;
        if (Holding(Hold.PourJuice, juicerObject)) Say("Move the mouse up to tip it, down to stop.", 2.5f);

        Vector3 toPlayer = TowardPlayer(glassTop);
        tip = Mathf.Clamp01(tip + Mouse().y * 0.035f);

        // Juicer above the glass, tipped by the mouse
        Vector3 lip = glassTop + Vector3.up * glassRadius * 1.6f;
        if (posed != null)
            PlaceBy(posed, Quaternion.LookRotation(-toPlayer) * Quaternion.Euler(115f * tip, 0f, 0f),
                    BoxPoint(posed, new Vector3(0f, 1f, 1f)), lip);

        // The fill line
        float lineY = Mathf.Lerp(bottom + (top - bottom) * 0.09f, top, fillLine);
        ShowRing(true, new Vector3(glassTop.x, lineY, glassTop.z), glassRadius * 2.25f);

        float flow = tip > 0.3f ? Mathf.Pow((tip - 0.3f) / 0.7f, 1.5f) * juicePourRate : 0f;
        float amount = Mathf.Min(juice, flow * Time.deltaTime);
        if (amount > 0f)
        {
            juice -= amount;
            bool splashing = tip > 0.85f;
            glassFill += splashing ? amount * 0.4f : amount;
            if (splashing)
            {
                Say("Too fast! It's splashing everywhere.", 0.8f);
                if (Random.value < 0.4f)
                {
                    Vector2 d = Random.insideUnitCircle.normalized;
                    Drop(glassTop, new Vector3(d.x, 0.8f, d.y) * glassRadius * 6f, glassRadius * 0.18f, Juice, bottom);
                }
            }
            if (glassFill > 1f)
            {
                glassFill = 1f;
                Say("It's overflowing!", 0.8f);
                if (Random.value < 0.3f)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * glassRadius;
                    Drop(glassTop + new Vector3(d.x, 0f, d.y), Vector3.zero, glassRadius * 0.15f, Juice, bottom);
                }
            }

            float surface = Mathf.Lerp(bottom + (top - bottom) * 0.09f, top, glassFill);
            ShowStream(lip, new Vector3(lip.x, surface, lip.z), glassRadius * 0.35f * Mathf.Clamp(flow / juicePourRate, 0.25f, 1f), Juice);
            glass.SetFill(glassFill, Juice);
            juicer?.SetFill(juice / (juicePerOrange * orangesNeeded), Juice);
        }
        else HideStream();

        if (hud != null) hud.ShowProgress("Mouse up/down to tip it. Fill to the line!", glassFill / fillLine);
    }

    void JuicePourStopped()
    {
        if (step != Step.PourJuice) return;
        if (glassFill >= fillLine - 0.03f)
            Advance(Step.Eat, glassFill > 0.99f ? "Bit full, but breakfast is ready! Eat it at the counter."
                                                : "Filled to the line! Breakfast is ready. Eat it at the counter.");
        else if (juice <= 0.001f) Say("Not enough juice. Squeeze another orange.", 2.5f);
        else Say("Fill it up to the line.", 1.5f);
    }

    // ---------- Starting over ----------

    void ResetHands()
    {
        if (hold != Hold.None) EndHold();
        ClearBlobs();
        ClearSpots();
        panCells = coveredCells = 0;
        bowlLeft = 1f;
        spotsPushed = scorchCount = 0;
        flipped = flipping = false;
        side2 = 0f;
    }
}
