// ============================================================================
//  3D 패널티킥 챌린지 (유니티 단일 스크립트)
//  사용법: 이 파일을 Assets 폴더 아무 곳에 넣고 Play 버튼만 누르면 됩니다.
//  (씬 세팅, 오브젝트 연결, 태그/레이어 설정 모두 필요 없음 — 전부 코드로 생성)
//  Unity 2021 이상 / Built-in, URP 모두 동작 / 구/신 Input System 모두 동작
// ============================================================================
#pragma warning disable CS0618
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public enum ShotType { Straight, CurveL, CurveR, OutL, OutR }

[System.Serializable] public class RankEntry { public string n; public int s; public int g; public long id; }
[System.Serializable] public class RankData { public List<RankEntry> list = new List<RankEntry>(); }

// ---------------------------------------------------------------- 공
public class PenaltyBall : MonoBehaviour
{
    public float wind;
    public bool inGoal, saved, hitPost;
    public Vector3 crossPoint;
    Rigidbody rb; Vector3 startPos; bool flying; float sideAccel; int sideSign;
    const float WindAccel = 1.5f;

    Vector3 Vel() {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }
    void SetVel(Vector3 v) {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
    public Vector3 Velocity { get { return Vel(); } }

    void Awake() { rb = GetComponent<Rigidbody>(); startPos = transform.position; rb.isKinematic = true; }

    public void ResetBall() {
        flying = false; inGoal = saved = hitPost = false;
        if (!rb.isKinematic) { SetVel(Vector3.zero); rb.angularVelocity = Vector3.zero; }
        rb.isKinematic = true;
        transform.SetPositionAndRotation(startPos, Quaternion.identity);
    }

    // target: 골대 평면에서 맞히려는 점 / 반환값: 비행 시간(초)
    public float Kick(Vector3 target, float speed, ShotType type) {
        switch (type) {
            case ShotType.CurveL: sideAccel = 8f; sideSign = -1; break;
            case ShotType.CurveR: sideAccel = 8f; sideSign = 1; break;
            case ShotType.OutL: sideAccel = 3f; sideSign = -1; break;
            case ShotType.OutR: sideAccel = 3f; sideSign = 1; break;
            default: sideAccel = 0f; sideSign = 0; break;
        }
        Vector3 s = startPos;
        Vector3 flat = new Vector3(target.x - s.x, 0f, target.z - s.z);
        float t = flat.magnitude / speed;
        Vector3 right = Vector3.Cross(Vector3.up, flat.normalized);
        Vector3 aimFlat = flat - right * (0.5f * sideAccel * sideSign * t * t); // 휘는 만큼 반대로 겨눔
        Vector3 v = aimFlat / t;
        v.y = (target.y - s.y + 0.5f * 9.81f * t * t) / t;
        rb.isKinematic = false;
        SetVel(v);
        flying = true;
        return t;
    }

    void FixedUpdate() {
        if (!flying || rb.isKinematic) return;
        Vector3 v = Vel(); v.y = 0f;
        if (v.sqrMagnitude < 1f) return;
        Vector3 right = Vector3.Cross(Vector3.up, v.normalized);
        rb.AddForce(right * (sideAccel * sideSign + wind * WindAccel), ForceMode.Acceleration); // 마그누스 + 바람
        rb.AddTorque(Vector3.up * (-sideSign * 6f), ForceMode.Acceleration);
    }

    void OnCollisionEnter(Collision c) {
        if (!flying) return;
        string n = c.collider.name;
        if (c.collider.GetComponentInParent<GoalKeeper>() != null) saved = true;
        else if (n.StartsWith("Post")) hitPost = true;
        else if (n == "Net") SetVel(Vel() * 0.15f);
    }
    void OnTriggerEnter(Collider o) {
        if (flying && !inGoal && o.name == "GoalZone") { inGoal = true; crossPoint = transform.position; }
    }
}

// ---------------------------------------------------------------- 골키퍼
public class GoalKeeper : MonoBehaviour
{
    public float halfW = 3.66f, goalH = 2.44f, baseSpeed = 5f, speedPerKick = 0.2f;
    Rigidbody rb; Vector3 home, target; float speed;

    void Awake() { rb = GetComponent<Rigidbody>(); rb.isKinematic = true; home = transform.position; target = home; speed = baseSpeed; }

    public void ResetKeeper() { target = home; transform.SetPositionAndRotation(home, Quaternion.identity); }

    public void React(PenaltyBall ball, int kickIndex, bool weakShot) {
        speed = baseSpeed + kickIndex * speedPerKick;
        Vector3 p = ball.transform.position, v = ball.Velocity;
        float tt = (home.z - p.z) / Mathf.Max(0.1f, v.z);
        float x = p.x + v.x * tt;                                   // 휘어짐을 모르고 직선으로 예측
        float y = p.y + v.y * tt - 0.5f * 9.81f * tt * tt;
        float noise = weakShot ? 0.2f : 0.55f;
        x += Random.Range(-noise, noise);
        y += Random.Range(-noise, noise) * 0.6f;
        if (Random.value < 0.1f) { x = (Random.value < 0.5f ? -1f : 1f) * Random.Range(1f, 3f); y = Random.Range(0.6f, 1.6f); }
        float lim = halfW - 0.35f;
        target = new Vector3(home.x + Mathf.Clamp(x - home.x, -lim, lim), Mathf.Clamp(y - 1f, 0f, 0.9f), home.z);
    }

    void FixedUpdate() {
        Vector3 np = Vector3.MoveTowards(rb.position, target, speed * Time.fixedDeltaTime);
        rb.MovePosition(np);
        rb.MoveRotation(Quaternion.Euler(0f, 0f, -(np.x - home.x) / halfW * 60f));
    }
}

// ---------------------------------------------------------------- 조준 패드 (화면 터치/드래그)
public class AimPad : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public System.Action<Vector2> onAim;
    public void OnPointerDown(PointerEventData e) { if (onAim != null) onAim(e.position); }
    public void OnDrag(PointerEventData e) { if (onAim != null) onAim(e.position); }
}

// ---------------------------------------------------------------- 게임 본체
public class PenaltyGame : MonoBehaviour
{
    const float HalfW = 3.66f, GoalH = 2.44f, KickZ = -11f;
    static readonly float[] Speed = { 26f, 18f, 18f, 22f, 22f };
    static readonly string[] Names = { "직선슛", "감아차기\n◀", "감아차기\n▶", "아웃프런트\n◀", "아웃프런트\n▶" };
    static readonly string[] Desc = {
        "가장 빠르고 곧게 날아가요. 코너를 노리세요.",
        "크게 휘어 왼쪽으로 꺾여요. 느리지만 키퍼가 속아요.",
        "크게 휘어 오른쪽으로 꺾여요. 느리지만 키퍼가 속아요.",
        "발등 바깥으로 차서 살짝 왼쪽으로 휘고 빨라요.",
        "발등 바깥으로 차서 살짝 오른쪽으로 휘고 빨라요." };
    enum S { Menu, Aim, Power, Fly, Result, End }

    static bool booted;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatic() { booted = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (booted) return; booted = true; new GameObject("PenaltyGame").AddComponent<PenaltyGame>(); }

    // 월드
    Camera cam; PenaltyBall ball; GoalKeeper keeper; Transform crosshair; ParticleSystem confetti; AudioSource au;
    Vector3 camBase = new Vector3(0f, 1.9f, -15.5f);
    // UI
    Font font; Canvas canvas;
    Text hudText, scoreText, windText, msgText, helpText, shootLabel, menuRank, endText, endRank;
    Button shootBtn; Button[] typeBtns = new Button[5]; RectTransform marker;
    GameObject menuPanel, endPanel; InputField nameInput; Button saveBtn;
    // 상태
    S st = S.Menu; int ti; Vector3 aimPoint = new Vector3(0f, 1.2f, 0f);
    float pw, pdir = 1f, wind; bool rec = true; int N = 7;
    List<bool> shots = new List<bool>(), cpu = new List<bool>();
    int goals, cpuG, score, combo, lastRank = -1;

    void Awake() { BuildWorld(); BuildUI(); ShowMenu(); }

    // ======================================================== 월드 만들기
    GameObject Prim(PrimitiveType t, string n, Vector3 pos, Vector3 sc, Color c, bool col = false, Transform parent = null) {
        var g = GameObject.CreatePrimitive(t); g.name = n;
        if (parent != null) g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = sc;
        if (!col) Destroy(g.GetComponent<Collider>());
        var r = g.GetComponent<Renderer>(); var m = new Material(r.sharedMaterial); m.color = c; r.sharedMaterial = m;
        return g;
    }
    GameObject InvisibleBox(string n, Vector3 pos, Vector3 size) {
        var g = new GameObject(n); g.transform.position = pos; g.AddComponent<BoxCollider>().size = size; return g;
    }
    Material SpriteMat(Texture2D tex) { var m = new Material(Shader.Find("Sprites/Default")); m.mainTexture = tex; return m; }
    GameObject NetQuad(string n, Vector3 pos, Vector3 euler, Vector2 size, Material m) {
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = n; Destroy(g.GetComponent<Collider>());
        g.transform.position = pos; g.transform.eulerAngles = euler; g.transform.localScale = new Vector3(size.x, size.y, 1f);
        g.GetComponent<Renderer>().sharedMaterial = m; return g;
    }

    void BuildWorld() {
        // 카메라
        cam = Camera.main;
        if (cam == null) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.45f, 0.7f, 0.95f);
        cam.fieldOfView = 50f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
        cam.transform.SetPositionAndRotation(camBase, Quaternion.LookRotation(new Vector3(0f, 1.2f, 0f) - camBase));
        // 조명
        if (Object.FindObjectsOfType<Light>().Length == 0) {
            var lg = new GameObject("Sun"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional;
            l.intensity = 1.15f; l.shadows = LightShadows.Soft; lg.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }
        au = gameObject.AddComponent<AudioSource>();

        // 잔디 + 줄무늬
        var grass = new Color(0.16f, 0.52f, 0.2f);
        Prim(PrimitiveType.Cube, "Ground", new Vector3(0f, -0.1f, 15f), new Vector3(70f, 0.2f, 90f), grass, true);
        for (int i = 0; i < 12; i++)
            if (i % 2 == 0) Prim(PrimitiveType.Cube, "Stripe", new Vector3(0f, 0.004f, -28f + i * 5f), new Vector3(70f, 0.01f, 5f), new Color(0.13f, 0.45f, 0.17f));
        // 라인
        var white = new Color(0.95f, 0.95f, 0.95f);
        Prim(PrimitiveType.Cube, "GoalLine", new Vector3(0f, 0.012f, 0f), new Vector3(60f, 0.01f, 0.12f), white);
        Prim(PrimitiveType.Cube, "SixYard", new Vector3(0f, 0.012f, -5.5f), new Vector3(18.32f, 0.01f, 0.12f), white);
        Prim(PrimitiveType.Cube, "SixL", new Vector3(-9.16f, 0.012f, -2.75f), new Vector3(0.12f, 0.01f, 5.5f), white);
        Prim(PrimitiveType.Cube, "SixR", new Vector3(9.16f, 0.012f, -2.75f), new Vector3(0.12f, 0.01f, 5.5f), white);
        Prim(PrimitiveType.Cube, "Penalty", new Vector3(0f, 0.012f, -16.5f), new Vector3(40.32f, 0.01f, 0.12f), white);
        Prim(PrimitiveType.Cube, "PenL", new Vector3(-20.16f, 0.012f, -8.25f), new Vector3(0.12f, 0.01f, 16.5f), white);
        Prim(PrimitiveType.Cube, "PenR", new Vector3(20.16f, 0.012f, -8.25f), new Vector3(0.12f, 0.01f, 16.5f), white);
        Prim(PrimitiveType.Cylinder, "Spot", new Vector3(0f, 0.012f, KickZ), new Vector3(0.3f, 0.005f, 0.3f), white);

        // 골대
        Prim(PrimitiveType.Cylinder, "PostL", new Vector3(-HalfW, GoalH / 2f, 0f), new Vector3(0.12f, GoalH / 2f, 0.12f), Color.white, true);
        Prim(PrimitiveType.Cylinder, "PostR", new Vector3(HalfW, GoalH / 2f, 0f), new Vector3(0.12f, GoalH / 2f, 0.12f), Color.white, true);
        var bar = Prim(PrimitiveType.Cylinder, "PostTop", new Vector3(0f, GoalH, 0f), new Vector3(0.12f, HalfW, 0.12f), Color.white, true);
        bar.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        // 그물 (보이는 것) + 그물 (물리용 보이지 않는 벽)
        var netMat = SpriteMat(NetTex());
        NetQuad("NetBack", new Vector3(0f, GoalH / 2f, 2f), Vector3.zero, new Vector2(2 * HalfW, GoalH), netMat);
        NetQuad("NetL", new Vector3(-HalfW, GoalH / 2f, 1f), new Vector3(0f, 90f, 0f), new Vector2(2f, GoalH), netMat);
        NetQuad("NetR", new Vector3(HalfW, GoalH / 2f, 1f), new Vector3(0f, 90f, 0f), new Vector2(2f, GoalH), netMat);
        NetQuad("NetTop", new Vector3(0f, GoalH, 1f), new Vector3(90f, 0f, 0f), new Vector2(2 * HalfW, 2f), netMat);
        InvisibleBox("Net", new Vector3(0f, 1.5f, 2.15f), new Vector3(10f, 4f, 0.2f));
        InvisibleBox("Net", new Vector3(-HalfW - 0.1f, 1.5f, 1f), new Vector3(0.2f, 4f, 2.3f));
        InvisibleBox("Net", new Vector3(HalfW + 0.1f, 1.5f, 1f), new Vector3(0.2f, 4f, 2.3f));
        InvisibleBox("Net", new Vector3(0f, GoalH + 0.1f, 1f), new Vector3(8f, 0.2f, 2.3f));
        var zone = new GameObject("GoalZone"); zone.transform.position = new Vector3(0f, GoalH / 2f, 0.5f);
        var zc = zone.AddComponent<BoxCollider>(); zc.isTrigger = true; zc.size = new Vector3(2 * HalfW - 0.2f, GoalH - 0.1f, 0.9f);

        // 관중석 + 광고판
        Color[] pal = { new Color(.9f, .25f, .25f), new Color(.25f, .45f, .9f), new Color(.95f, .85f, .3f), new Color(.95f, .95f, .95f), new Color(.3f, .8f, .4f) };
        for (int r = 0; r < 4; r++)
            for (int c = -16; c <= 16; c++) {
                float jx = Random.Range(-0.15f, 0.15f);
                Prim(PrimitiveType.Cube, "Fan", new Vector3(c * 1.1f + jx, 1.4f + r * 0.9f, 13f + r * 1.2f), new Vector3(0.8f, 0.8f, 0.8f), pal[Random.Range(0, pal.Length)]);
            }
        Prim(PrimitiveType.Cube, "Stand", new Vector3(0f, 1.5f, 15f), new Vector3(40f, 3f, 6f), new Color(0.3f, 0.3f, 0.34f));
        for (int i = -3; i <= 3; i++)
            Prim(PrimitiveType.Cube, "Ad", new Vector3(i * 5.5f, 0.45f, 9f), new Vector3(5.2f, 0.9f, 0.1f), i % 2 == 0 ? new Color(0.9f, 0.2f, 0.2f) : new Color(0.15f, 0.35f, 0.8f));

        // 공
        var bg = GameObject.CreatePrimitive(PrimitiveType.Sphere); bg.name = "Ball";
        bg.transform.position = new Vector3(0f, 0.11f, KickZ); bg.transform.localScale = Vector3.one * 0.22f;
        var bm = new Material(bg.GetComponent<Renderer>().sharedMaterial); bm.color = Color.white; bm.mainTexture = BallTex();
        bg.GetComponent<Renderer>().sharedMaterial = bm;
        var brb = bg.AddComponent<Rigidbody>(); brb.mass = 0.43f; brb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        brb.interpolation = RigidbodyInterpolation.Interpolate;
        ball = bg.AddComponent<PenaltyBall>();

        // 골키퍼
        var kg = new GameObject("Keeper"); kg.transform.position = Vector3.zero;
        var krb = kg.AddComponent<Rigidbody>(); krb.isKinematic = true;
        var kb = kg.AddComponent<BoxCollider>(); kb.center = new Vector3(0f, 1f, 0f); kb.size = new Vector3(1.8f, 1.9f, 0.5f);
        var yel = new Color(0.95f, 0.8f, 0.1f); var tr = kg.transform;
        Prim(PrimitiveType.Capsule, "Body", new Vector3(0f, 1.15f, 0f), new Vector3(0.5f, 0.5f, 0.32f), yel, false, tr);
        Prim(PrimitiveType.Sphere, "Head", new Vector3(0f, 1.8f, 0f), Vector3.one * 0.28f, new Color(0.96f, 0.8f, 0.65f), false, tr);
        var aL = Prim(PrimitiveType.Capsule, "ArmL", new Vector3(-0.42f, 1.5f, 0f), new Vector3(0.13f, 0.38f, 0.13f), yel, false, tr); aL.transform.localRotation = Quaternion.Euler(0f, 0f, -30f);
        var aR = Prim(PrimitiveType.Capsule, "ArmR", new Vector3(0.42f, 1.5f, 0f), new Vector3(0.13f, 0.38f, 0.13f), yel, false, tr); aR.transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
        Prim(PrimitiveType.Sphere, "GloveL", new Vector3(-0.62f, 1.82f, 0f), Vector3.one * 0.2f, new Color(0.95f, 0.5f, 0.1f), false, tr);
        Prim(PrimitiveType.Sphere, "GloveR", new Vector3(0.62f, 1.82f, 0f), Vector3.one * 0.2f, new Color(0.95f, 0.5f, 0.1f), false, tr);
        Prim(PrimitiveType.Capsule, "LegL", new Vector3(-0.14f, 0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), new Color(0.12f, 0.12f, 0.15f), false, tr);
        Prim(PrimitiveType.Capsule, "LegR", new Vector3(0.14f, 0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), new Color(0.12f, 0.12f, 0.15f), false, tr);
        keeper = kg.AddComponent<GoalKeeper>();

        // 조준점 (골대 앞 허공)
        var ch = GameObject.CreatePrimitive(PrimitiveType.Quad); ch.name = "Crosshair"; Destroy(ch.GetComponent<Collider>());
        ch.transform.localScale = new Vector3(0.7f, 0.7f, 1f); ch.GetComponent<Renderer>().sharedMaterial = SpriteMat(CrossTex());
        crosshair = ch.transform;

        // 콘페티
        var cg2 = new GameObject("Confetti"); cg2.transform.position = new Vector3(0f, 2.2f, -1f);
        confetti = cg2.AddComponent<ParticleSystem>();
        var main = confetti.main; main.startLifetime = 1.8f; main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
        main.startSize = 0.14f; main.gravityModifier = 1.2f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.1f), new Color(0.2f, 0.9f, 0.9f));
        var em = confetti.emission; em.rateOverTime = 0f;
        var sh = confetti.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
        cg2.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default"));
        confetti.Clear();
    }

    Texture2D NetTex() {
        var t = new Texture2D(256, 128, TextureFormat.RGBA32, false);
        for (int x = 0; x < 256; x++) for (int y = 0; y < 128; y++)
            t.SetPixel(x, y, (x % 16 < 2 || y % 16 < 2) ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 1f, 1f, 0f));
        t.Apply(); return t;
    }
    Texture2D BallTex() {
        var t = new Texture2D(128, 64);
        for (int x = 0; x < 128; x++) for (int y = 0; y < 64; y++) {
            float u = x / 128f * 8f, v = y / 64f * 4f, fu = u - Mathf.Floor(u) - 0.5f, fv = v - Mathf.Floor(v) - 0.5f;
            bool patch = (fu * fu + fv * fv) < 0.07f && (((int)u + (int)v) % 2 == 0);
            t.SetPixel(x, y, patch ? new Color(0.12f, 0.12f, 0.12f) : Color.white);
        }
        t.Apply(); return t;
    }
    Texture2D CrossTex() {
        var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int x = 0; x < 64; x++) for (int y = 0; y < 64; y++) {
            float dx = x - 31.5f, dy = y - 31.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
            bool on = (d > 24f && d < 29f) || (Mathf.Abs(dx) < 2f && d < 31f) || (Mathf.Abs(dy) < 2f && d < 31f);
            t.SetPixel(x, y, on ? new Color(1f, 0.2f, 0.15f, 1f) : new Color(0, 0, 0, 0));
        }
        t.Apply(); return t;
    }

    // ======================================================== UI 만들기
    GameObject UIObj(string n, Transform p) { var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return g; }
    RectTransform Fit(GameObject g, float x0, float y0, float x1, float y1) {
        var r = g.GetComponent<RectTransform>(); r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = r.offsetMax = Vector2.zero; return r;
    }
    Text Label(Transform p, string n, int size, TextAnchor a, Color c, float x0, float y0, float x1, float y1) {
        var g = UIObj(n, p); Fit(g, x0, y0, x1, y1); var t = g.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.alignment = a; t.color = c; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
    }
    Button Btn(Transform p, string label, int size, Color bg, float x0, float y0, float x1, float y1, out Text lab) {
        var g = UIObj("Btn", p); Fit(g, x0, y0, x1, y1); var im = g.AddComponent<Image>(); im.color = bg;
        var b = g.AddComponent<Button>(); b.targetGraphic = im;
        lab = Label(g.transform, "T", size, TextAnchor.MiddleCenter, Color.white, 0f, 0f, 1f, 1f); lab.text = label; return b;
    }
    Button Btn(Transform p, string label, int size, Color bg, float x0, float y0, float x1, float y1) { Text t; return Btn(p, label, size, bg, x0, y0, x1, y1, out t); }

    void BuildUI() {
        font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "NanumGothic", "Noto Sans CJK KR", "Noto Sans KR", "Arial" }, 40);
        if (Object.FindObjectOfType<EventSystem>() == null) {
            var eg = new GameObject("EventSystem"); eg.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            eg.AddComponent<InputSystemUIInputModule>();
#else
            eg.AddComponent<StandaloneInputModule>();
#endif
        }
        var cgo = new GameObject("PenaltyUI"); canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var sc = cgo.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1080f, 1920f); sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        var root = cgo.transform;

        // 전체 화면 조준 패드 (가장 뒤)
        var pad = UIObj("AimPad", root); Fit(pad, 0f, 0f, 1f, 1f); var pim = pad.AddComponent<Image>(); pim.color = new Color(0, 0, 0, 0);
        pad.AddComponent<AimPad>().onAim = OnAim;

        hudText = Label(root, "Hud", 52, TextAnchor.MiddleCenter, Color.white, 0f, 0.94f, 1f, 1f);
        scoreText = Label(root, "Score", 44, TextAnchor.MiddleCenter, Color.white, 0f, 0.875f, 1f, 0.94f);
        windText = Label(root, "Wind", 40, TextAnchor.MiddleLeft, Color.white, 0.04f, 0.82f, 0.5f, 0.875f);
        msgText = Label(root, "Msg", 110, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.1f), 0f, 0.5f, 1f, 0.68f);
        var ol = msgText.gameObject.AddComponent<Outline>(); ol.effectColor = Color.black; ol.effectDistance = new Vector2(4f, -4f);
        helpText = Label(root, "Help", 36, TextAnchor.MiddleCenter, Color.white, 0.04f, 0.215f, 0.96f, 0.275f);
        var hol = helpText.gameObject.AddComponent<Outline>(); hol.effectColor = Color.black; hol.effectDistance = new Vector2(2f, -2f);

        for (int i = 0; i < 5; i++) {
            int k = i;
            typeBtns[i] = Btn(root, Names[i], 34, new Color(0.15f, 0.2f, 0.28f, 0.92f), 0.03f + i * 0.19f, 0.135f, 0.03f + i * 0.19f + 0.18f, 0.21f);
            typeBtns[i].onClick.AddListener(() => { if (st == S.Aim) { ti = k; SetHelp(); Highlight(); } });
        }
        // 파워 게이지 (초록 구간은 좁게)
        var gg = UIObj("Gauge", root); Fit(gg, 0.05f, 0.095f, 0.95f, 0.125f); var raw = gg.AddComponent<RawImage>(); raw.raycastTarget = false;
        var gt = new Texture2D(100, 1) { filterMode = FilterMode.Point };
        for (int i = 0; i < 100; i++)
            gt.SetPixel(i, 0, i < 45 ? new Color(.91f, .3f, .24f) : i < 58 ? new Color(.95f, .77f, .06f) : i < 72 ? new Color(.18f, .8f, .44f) : i < 85 ? new Color(.95f, .77f, .06f) : new Color(.9f, .49f, .13f));
        gt.Apply(); raw.texture = gt;
        var mk = UIObj("Marker", gg.transform); var mim = mk.AddComponent<Image>(); mim.color = Color.white; mim.raycastTarget = false;
        marker = mk.GetComponent<RectTransform>(); marker.anchorMin = new Vector2(0f, -0.2f); marker.anchorMax = new Vector2(0f, 1.2f); marker.sizeDelta = new Vector2(10f, 0f);
        shootBtn = Btn(root, "슛 준비", 52, new Color(0.12f, 0.6f, 0.28f), 0.1f, 0.015f, 0.9f, 0.085f, out shootLabel);
        shootBtn.onClick.AddListener(OnShoot);

        // 메뉴 패널
        menuPanel = UIObj("Menu", root); Fit(menuPanel, 0f, 0f, 1f, 1f); menuPanel.AddComponent<Image>().color = new Color(0, 0, 0, 0.82f);
        Label(menuPanel.transform, "Title", 84, TextAnchor.MiddleCenter, Color.white, 0.05f, 0.82f, 0.95f, 0.93f).text = "3D 패널티킥 챌린지";
        Label(menuPanel.transform, "Sub", 36, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.8f), 0.08f, 0.76f, 0.92f, 0.82f).text = "바람과 골키퍼를 이기고 골을 넣어보세요!";
        var rb1 = Btn(menuPanel.transform, "기록 도전 (7킥)", 54, new Color(0.12f, 0.6f, 0.28f), 0.1f, 0.66f, 0.9f, 0.74f); rb1.onClick.AddListener(() => StartGame(true));
        var vb = Btn(menuPanel.transform, "VS 컴퓨터 (5킥씩 승부차기)", 50, new Color(0.29f, 0.44f, 0.65f), 0.1f, 0.56f, 0.9f, 0.64f); vb.onClick.AddListener(() => StartGame(false));
        menuRank = Label(menuPanel.transform, "Rank", 40, TextAnchor.UpperCenter, Color.white, 0.1f, 0.05f, 0.9f, 0.53f);

        // 종료 패널
        endPanel = UIObj("End", root); Fit(endPanel, 0f, 0f, 1f, 1f); endPanel.AddComponent<Image>().color = new Color(0, 0, 0, 0.82f);
        endText = Label(endPanel.transform, "EndT", 70, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.1f), 0.05f, 0.78f, 0.95f, 0.92f);
        nameInput = MakeInput(endPanel.transform, 0.15f, 0.68f, 0.85f, 0.76f);
        saveBtn = Btn(endPanel.transform, "순위표에 등록", 50, new Color(0.12f, 0.6f, 0.28f), 0.15f, 0.58f, 0.85f, 0.66f); saveBtn.onClick.AddListener(SaveRank);
        endRank = Label(endPanel.transform, "EndRank", 38, TextAnchor.UpperCenter, Color.white, 0.1f, 0.2f, 0.9f, 0.56f);
        var rt = Btn(endPanel.transform, "다시 도전", 48, new Color(0.12f, 0.6f, 0.28f), 0.08f, 0.08f, 0.48f, 0.16f); rt.onClick.AddListener(() => StartGame(rec));
        var mn = Btn(endPanel.transform, "메뉴로", 48, new Color(0.3f, 0.3f, 0.35f), 0.52f, 0.08f, 0.92f, 0.16f); mn.onClick.AddListener(ShowMenu);
    }
    InputField MakeInput(Transform p, float x0, float y0, float x1, float y1) {
        var g = UIObj("Input", p); Fit(g, x0, y0, x1, y1); var im = g.AddComponent<Image>(); im.color = new Color(1f, 1f, 1f, 0.95f);
        var f = g.AddComponent<InputField>();
        var tx = Label(g.transform, "Text", 46, TextAnchor.MiddleCenter, Color.black, 0.03f, 0f, 0.97f, 1f);
        var ph = Label(g.transform, "Ph", 42, TextAnchor.MiddleCenter, new Color(0, 0, 0, 0.4f), 0.03f, 0f, 0.97f, 1f); ph.text = "이름 (최대 8자)";
        f.textComponent = tx; f.placeholder = ph; f.characterLimit = 8; f.targetGraphic = im; return f;
    }

    // ======================================================== 메뉴 / 종료 / 순위표
    RankData LoadRank() {
        string j = PlayerPrefs.GetString("pk_rank", "");
        return string.IsNullOrEmpty(j) ? new RankData() : JsonUtility.FromJson<RankData>(j);
    }
    string RankString() {
        var d = LoadRank(); string s = "순위표 TOP 10 (이 기기)\n";
        if (d.list.Count == 0) return s + "\n아직 기록이 없어요. 첫 기록을 남겨보세요!";
        for (int i = 0; i < d.list.Count; i++)
            s += (i + 1) + ". " + d.list[i].n + "  " + d.list[i].s + "점 (" + d.list[i].g + "/7)" + (i == lastRank ? "  <- 내 기록" : "") + "\n";
        return s;
    }
    void ShowMenu() { st = S.Menu; menuPanel.SetActive(true); endPanel.SetActive(false); menuRank.text = RankString(); msgText.text = ""; }
    void StartGame(bool r) {
        rec = r; N = r ? 7 : 5; shots = new List<bool>(); cpu = new List<bool>();
        goals = cpuG = score = combo = 0; lastRank = -1;
        menuPanel.SetActive(false); endPanel.SetActive(false); RenderScore(); ResetRound();
    }
    void EndGame() {
        st = S.End; msgText.text = ""; endPanel.SetActive(true);
        if (rec) {
            endText.text = "기록 종료!\n" + goals + "골 / " + N + "킥  ·  " + score + "점";
            nameInput.gameObject.SetActive(true); saveBtn.gameObject.SetActive(true); nameInput.text = PlayerPrefs.GetString("pk_name", "");
            endRank.text = RankString();
        } else {
            endText.text = (goals > cpuG ? "승리!" : goals < cpuG ? "패배..." : "무승부") + "\n나 " + goals + " : " + cpuG + " 컴퓨터";
            nameInput.gameObject.SetActive(false); saveBtn.gameObject.SetActive(false); endRank.text = "";
        }
    }
    void SaveRank() {
        string n = nameInput.text.Trim(); if (n.Length > 8) n = n.Substring(0, 8); if (n == "") n = "익명";
        PlayerPrefs.SetString("pk_name", n);
        var d = LoadRank(); var me = new RankEntry { n = n, s = score, g = goals, id = System.DateTime.Now.Ticks };
        d.list.Add(me); d.list.Sort((a, b) => b.s != a.s ? b.s.CompareTo(a.s) : a.id.CompareTo(b.id));
        if (d.list.Count > 10) d.list.RemoveRange(10, d.list.Count - 10);
        PlayerPrefs.SetString("pk_rank", JsonUtility.ToJson(d)); PlayerPrefs.Save();
        lastRank = d.list.FindIndex(x => x.id == me.id);
        nameInput.gameObject.SetActive(false); saveBtn.gameObject.SetActive(false);
        endText.text = lastRank == 0 ? "1등 등극!" : lastRank > 0 ? (lastRank + 1) + "위에 올랐어요!" : "등록 완료";
        endRank.text = RankString();
    }

    // ======================================================== 게임 진행
    void ResetRound() {
        ball.ResetBall(); keeper.ResetKeeper(); msgText.text = "";
        wind = Mathf.Round(Random.Range(-1f, 1f) * 10f) / 10f;
        windText.text = "바람 " + (wind > 0.15f ? "→" : wind < -0.15f ? "←" : "·") + " " + Mathf.Abs(wind * 10f).ToString("0") + "m/s";
        st = S.Aim; pw = 0f; pdir = 1f; marker.anchorMin = new Vector2(0f, -0.2f); marker.anchorMax = new Vector2(0f, 1.2f);
        aimPoint = new Vector3(0f, 1.2f, 0f); crosshair.position = aimPoint + Vector3.back * 0.05f; crosshair.gameObject.SetActive(true);
        SetHelp(); Highlight();
    }
    void Highlight() { for (int i = 0; i < 5; i++) typeBtns[i].image.color = i == ti ? new Color(0.12f, 0.6f, 0.28f) : new Color(0.15f, 0.2f, 0.28f, 0.92f); }
    void SetHelp() {
        string h = Desc[ti];
        if (st == S.Aim) h += "  화면을 터치해서 조준하세요.";
        if (st == S.Power) h = "초록 구간(좁아요!)에서 누르면 가장 정확해요. 노랑은 흔들리고 빨강/주황은 위험해요!";
        if (st == S.Fly || st == S.Result) h = "";
        helpText.text = h;
        shootLabel.text = st == S.Power ? "지금 차기!" : "슛 준비";
        shootBtn.interactable = st == S.Aim || st == S.Power;
    }
    void RenderScore() {
        string a = "";
        if (rec) {
            for (int i = 0; i < N; i++) a += i < shots.Count ? (shots[i] ? "O " : "X ") : "- ";
            hudText.text = "점수 " + score + (combo > 1 ? "   콤보 " + combo : "");
        } else {
            string c = "컴 "; a = "나 ";
            for (int i = 0; i < N; i++) { a += i < shots.Count ? (shots[i] ? "O " : "X ") : "- "; c += i < cpu.Count ? (cpu[i] ? "O " : "X ") : "- "; }
            a += "\n" + c; hudText.text = "나 " + goals + " : " + cpuG + " 컴퓨터";
        }
        scoreText.text = a;
    }
    void OnAim(Vector2 screen) {
        if (st != S.Aim) return;
        var plane = new Plane(Vector3.back, Vector3.zero);
        var ray = cam.ScreenPointToRay(screen); float d;
        if (!plane.Raycast(ray, out d)) return;
        var p = ray.GetPoint(d);
        p.x = Mathf.Clamp(p.x, -HalfW - 0.8f, HalfW + 0.8f); p.y = Mathf.Clamp(p.y, 0.15f, GoalH + 0.6f); p.z = 0f;
        aimPoint = p; crosshair.position = p + Vector3.back * 0.05f;
    }
    void OnShoot() {
        if (st == S.Aim) { st = S.Power; pw = 0f; pdir = 1f; SetHelp(); }
        else if (st == S.Power) Fire();
    }
    void Update() {
        if (st != S.Power) return;
        pw += pdir * 130f * Time.deltaTime;
        if (pw >= 100f) { pw = 100f; pdir = -1f; }
        if (pw <= 0f) { pw = 0f; pdir = 1f; }
        marker.anchorMin = new Vector2(pw / 100f, -0.2f); marker.anchorMax = new Vector2(pw / 100f, 1.2f);
    }
    void Fire() {
        st = S.Fly; crosshair.gameObject.SetActive(false); SetHelp(); Tone(180f, 0.12f);
        float e = pw < 45f ? 1.0f : (pw >= 58f && pw <= 72f) ? 0.12f : pw <= 85f ? 0.55f : 1.4f;   // 구간별 정확도
        Vector3 tgt = aimPoint + new Vector3(Random.Range(-e, e), Random.Range(-e, e) * 0.7f, 0f);
        if (pw > 85f) tgt.y += (pw - 85f) * 0.12f;                                                   // 너무 세면 떠버림
        tgt.y = Mathf.Max(0.1f, tgt.y);
        float spd = Speed[ti] * (pw < 45f ? 0.85f : Mathf.Lerp(0.9f, 1.1f, pw / 100f));
        ball.wind = wind;
        StartCoroutine(ShotRoutine(tgt, spd));
    }
    IEnumerator ShotRoutine(Vector3 tgt, float spd) {
        float ft = ball.Kick(tgt, spd, (ShotType)ti);
        yield return new WaitForSeconds(ft * 0.3f);
        keeper.React(ball, shots.Count, pw < 45f);
        float t = 0f;
        while (t < 3f && !ball.saved && !ball.inGoal) { t += Time.deltaTime; yield return null; }
        if (ball.saved || ball.inGoal) yield return new WaitForSeconds(0.3f);
        st = S.Result;
        bool ok = false; string main, sub = "";
        if (ball.saved) { main = "선방!"; Tone(200f, 0.25f); }
        else if (ball.inGoal) {
            ok = true; main = "골!!!"; confetti.Emit(120); Tone(660f, 0.2f); Invoke("GoalTone", 0.12f);
            float de = HalfW - Mathf.Abs(ball.crossPoint.x), dv = GoalH - ball.crossPoint.y;
            int pts = 100; string tag = "";
            if (de < 0.9f && dv < 0.9f) { pts += 120; tag = "톱코너! "; }
            else if (de < 0.9f || dv < 0.9f) { pts += 50; tag = "코너! "; }
            if (ti != 0) { pts += 30; tag += "휘어득점 "; }
            pts = Mathf.RoundToInt(pts * (1f + 0.5f * combo)); combo++; score += pts;
            sub = tag + "+" + pts + (combo > 1 ? " (콤보 x" + combo + ")" : "");
        }
        else { main = ball.hitPost ? "골대!" : "빗나감!"; Tone(150f, 0.3f); }
        if (ok) goals++; else combo = 0;
        shots.Add(ok);
        if (!rec) { bool c = Random.value < 0.62f; cpu.Add(c); if (c) cpuG++; }
        msgText.text = main + (sub != "" ? "\n<size=44>" + sub + "</size>" : "");
        msgText.supportRichText = true;
        RenderScore(); SetHelp();
        yield return new WaitForSeconds(1.8f);
        Next();
    }
    void GoalTone() { Tone(880f, 0.3f); }
    void Next() {
        if (shots.Count >= N) {
            if (rec || goals != cpuG || N >= 10) { EndGame(); return; }
            N++;                                   // 서든데스
        }
        RenderScore(); ResetRound();
    }
    void Tone(float f, float d) {
        int n = (int)(44100 * d); var c = AudioClip.Create("t", n, 1, 44100, false); var s = new float[n];
        for (int i = 0; i < n; i++) s[i] = Mathf.Sin(2f * Mathf.PI * f * i / 44100f) * Mathf.Pow(1f - (float)i / n, 2f) * 0.25f;
        c.SetData(s, 0); au.PlayOneShot(c);
    }

    // ======================================================== 카메라 연출
    void LateUpdate() {
        bool follow = st == S.Fly || st == S.Result;
        Vector3 tp = follow ? new Vector3(Mathf.Clamp(ball.transform.position.x * 0.35f, -2.5f, 2.5f), 1.9f, -13.2f) : camBase;
        cam.transform.position = Vector3.Lerp(cam.transform.position, tp, Time.deltaTime * 3f);
        Vector3 focus = new Vector3(0f, 1.2f, 0f);
        if (follow) focus = Vector3.Lerp(focus, ball.transform.position, 0.6f);
        var want = Quaternion.LookRotation(focus - cam.transform.position);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, want, Time.deltaTime * 5f);
    }
}
