using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Ayaz
{
    // Whole game flow: language -> menu -> (comic) -> Tünel chapter with stages, or free mode waves.
    public class Game : MonoBehaviour
    {
        public static string Lang = "tr";
        static string T(string tr, string en) => Lang == "tr" ? tr : en;

        // ---------- scene ----------
        Camera cam; Level level; Actor player; Volume volume; ColorAdjustments colorAdj; Vignette vignette;
        readonly List<Actor> enemies = new List<Actor>();
        Actor selim;
        string mode = "", state = "lang";

        // ---------- player state ----------
        float camYaw, camPitch = 14f, camDist = 3f;
        float bt = 100f; bool btOn; float diveT = -1f; Vector3 diveDir;
        int mag = 12; const int MagSize = 12; float reloadT = -1f; int tea = 2; float hurtT;
        Actor lockT; float deadT, endT; bool won;
        int kills, wave;
        Vector3? marker; GameObject markerGo;
        Vector3? checkpoint;

        // ---------- stages (Tünel) ----------
        class Stage { public string t, obj, msg, gate; public bool bt, end; public float[][] idle, wave; public Vector2? cp, mark; }
        List<Stage> stages; int stageI; string obj = "";

        static Vector3 G(float x, float z) => new Vector3(x, 0, -z); // Godot layout -> Unity

        void Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.shadowDistance = 45f;
            BuildCamera();
            gameObject.AddComponent<Sfx>();
            level = new GameObject("Level").AddComponent<Level>();
            level.BuildTunel();
            var surf = level.gameObject.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.Children;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.BuildNavMesh();
            level.AddGates();
            BuildUI();
        }

        void BuildCamera()
        {
            var go = new GameObject("Main Camera"); go.tag = "MainCamera";
            cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.02f, 0.025f, 0.035f);
            var ucd = cam.GetUniversalAdditionalCameraData(); ucd.renderPostProcessing = true; ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            go.AddComponent<AudioListener>();
            cam.transform.position = new Vector3(0, 2.2f, -15); cam.transform.rotation = Quaternion.Euler(10, 0, 0);
            var fill = new GameObject("fill").AddComponent<Light>(); fill.transform.SetParent(go.transform, false);
            fill.type = LightType.Point; fill.range = 4.5f; fill.intensity = 1.4f; fill.color = new Color(1f, 0.86f, 0.7f); fill.transform.localPosition = new Vector3(0.4f, 0.5f, 0);
            var vgo = new GameObject("Volume"); volume = vgo.AddComponent<Volume>(); volume.isGlobal = true;
            var prof = Resources.Load<VolumeProfile>("NoirProfile");
            if (prof != null) { volume.profile = Instantiate(prof); volume.profile.TryGet(out colorAdj); volume.profile.TryGet(out vignette); }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.34f, 0.33f, 0.31f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.018f; RenderSettings.fogColor = new Color(0.07f, 0.065f, 0.06f);
        }

        // ================= UI =================
        Font font; Canvas canvas; GameObject langPanel, menuPanel, hudPanel, comicPanel, endPanel;
        Text objText, ammoText, msgText, waveText, comicText, endTitle, endBody; Image hpFill, btFill, comicImg, hurtImg; float msgT;
        RectTransform stickBase, stickKnob;

        Text Label(Transform p, string s, int size, Vector2 anchor, Vector2 pos, Color c, TextAnchor al = TextAnchor.MiddleCenter, float w = 900)
        {
            var go = new GameObject("t", typeof(RectTransform)); go.transform.SetParent(p, false);
            var t = go.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = al;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(w, size * 1.6f);
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        Image Panel(Transform p, string n, Color c, bool full = true)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Image)); go.transform.SetParent(p, false);
            var rt = (RectTransform)go.transform;
            if (full) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
            var img = go.GetComponent<Image>(); img.color = c; return img;
        }

        Button Btn(Transform p, string s, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction a, int fs = 38, Color? fg = null)
        {
            var go = new GameObject(s, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(p, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            var b = go.GetComponent<Button>(); b.onClick.AddListener(a);
            Label(go.transform, s, fs, new Vector2(0.5f, 0.5f), Vector2.zero, fg ?? Color.white, TextAnchor.MiddleCenter, size.x);
            return b;
        }

        static Sprite circle;
        static Sprite Circle()
        {
            if (circle != null) return circle;
            int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float fillA = Mathf.Clamp01((0.97f - d) * 40f);
                float ring = Mathf.Clamp01((0.97f - d) * 40f) * Mathf.Clamp01((d - 0.9f) * 40f);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(fillA * 0.55f, ring)));
            }
            tex.Apply(); circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f)); return circle;
        }

        Button RoundBtn(Transform p, string s, Vector2 pos, float d, UnityEngine.Events.UnityAction down)
        {
            var b = Btn(p, s, new Vector2(1, 0), pos, new Vector2(d, d), new Color(0.08f, 0.1f, 0.16f, 0.75f), () => { }, 24);
            b.GetComponent<Image>().sprite = Circle();
            var et = b.gameObject.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown }; e.callback.AddListener(_ => down()); et.triggers.Add(e);
            return b;
        }

        void BuildUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = canvas.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.matchWidthOrHeight = 0.5f;
            var amber = new Color(1f, 0.72f, 0.3f);

            // HUD
            hudPanel = new GameObject("HUD", typeof(RectTransform)); hudPanel.transform.SetParent(canvas.transform, false);
            var hr = (RectTransform)hudPanel.transform; hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.offsetMin = hr.offsetMax = Vector2.zero;
            hurtImg = Panel(hudPanel.transform, "hurt", new Color(0.6f, 0.02f, 0.02f, 0f)); hurtImg.raycastTarget = false;
            var hpBg = Panel(hudPanel.transform, "hpbg", new Color(0, 0, 0, 0.45f), false); var hb = (RectTransform)hpBg.transform;
            hb.anchorMin = hb.anchorMax = new Vector2(0, 1); hb.anchoredPosition = new Vector2(150, -90); hb.sizeDelta = new Vector2(240, 22);
            hpFill = Panel(hpBg.transform, "hp", new Color(0.85f, 0.85f, 0.82f)); hpFill.type = Image.Type.Filled; hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            var btBg = Panel(hudPanel.transform, "btbg", new Color(0, 0, 0, 0.45f), false); var bb = (RectTransform)btBg.transform;
            bb.anchorMin = bb.anchorMax = new Vector2(0, 1); bb.anchoredPosition = new Vector2(150, -122); bb.sizeDelta = new Vector2(240, 14);
            btFill = Panel(btBg.transform, "bt", amber); btFill.type = Image.Type.Filled; btFill.fillMethod = Image.FillMethod.Horizontal;
            btFill.sprite = hpFill.sprite;
            ammoText = Label(hudPanel.transform, "", 46, new Vector2(1, 1), new Vector2(-170, -95), Color.white, TextAnchor.MiddleRight, 300);
            waveText = Label(hudPanel.transform, "", 26, new Vector2(1, 1), new Vector2(-170, -150), new Color(1, 1, 1, 0.7f), TextAnchor.MiddleRight, 300);
            objText = Label(hudPanel.transform, "", 30, new Vector2(0.5f, 1), new Vector2(0, -230), new Color(1, 0.95f, 0.85f), TextAnchor.MiddleCenter, 900);
            msgText = Label(hudPanel.transform, "", 42, new Vector2(0.5f, 0.62f), Vector2.zero, amber, TextAnchor.MiddleCenter, 1000);
            // touch controls
            var sb0 = Panel(hudPanel.transform, "stick", new Color(1, 1, 1, 0.16f), false); sb0.sprite = Circle(); sb0.raycastTarget = false;
            stickBase = (RectTransform)sb0.transform;
            stickBase.anchorMin = stickBase.anchorMax = Vector2.zero; stickBase.sizeDelta = new Vector2(230, 230); stickBase.gameObject.SetActive(false);
            var kn = Panel(stickBase, "knob", new Color(1, 1, 1, 0.45f), false); kn.sprite = Circle(); kn.raycastTarget = false;
            stickKnob = (RectTransform)kn.transform; stickKnob.sizeDelta = new Vector2(100, 100);
            RoundBtn(hudPanel.transform, T("AĞIR\nÇEKİM", "BULLET\nTIME"), new Vector2(-330, 170), 150, () => ToggleBT());
            RoundBtn(hudPanel.transform, T("ATLA", "DIVE"), new Vector2(-150, 300), 170, () => Dive());
            RoundBtn(hudPanel.transform, T("DOLDUR", "RELOAD"), new Vector2(-330, 360), 120, () => Reload());
            RoundBtn(hudPanel.transform, T("ÇAY", "TEA"), new Vector2(-140, 500), 120, () => DrinkTea());
            hudPanel.SetActive(false);

            // comic
            comicPanel = Panel(canvas.transform, "comic", new Color(0.02f, 0.02f, 0.03f, 1f)).gameObject;
            var ci = new GameObject("img", typeof(RectTransform), typeof(Image)); ci.transform.SetParent(comicPanel.transform, false);
            comicImg = ci.GetComponent<Image>(); comicImg.preserveAspect = true;
            var crt = (RectTransform)ci.transform; crt.anchorMin = new Vector2(0.04f, 0.38f); crt.anchorMax = new Vector2(0.96f, 0.86f); crt.offsetMin = crt.offsetMax = Vector2.zero;
            comicText = Label(comicPanel.transform, "", 40, new Vector2(0.5f, 0.24f), Vector2.zero, new Color(0.96f, 0.92f, 0.84f), TextAnchor.UpperCenter, 950);
            comicText.rectTransform.sizeDelta = new Vector2(950, 400);
            Label(comicPanel.transform, T("devam için dokun", "tap to continue"), 26, new Vector2(0.5f, 0.07f), Vector2.zero, new Color(1, 1, 1, 0.5f));
            var cb = comicPanel.AddComponent<Button>(); cb.onClick.AddListener(NextPanel);
            comicPanel.SetActive(false);

            // end
            endPanel = Panel(canvas.transform, "end", new Color(0.02f, 0.02f, 0.03f, 0.92f)).gameObject;
            endTitle = Label(endPanel.transform, "", 80, new Vector2(0.5f, 0.62f), Vector2.zero, amber);
            endBody = Label(endPanel.transform, "", 34, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white, TextAnchor.MiddleCenter, 900);
            Btn(endPanel.transform, T("MENÜ", "MENU"), new Vector2(0.5f, 0.34f), Vector2.zero, new Vector2(420, 110), amber, () => { Time.timeScale = 1; UnityEngine.SceneManagement.SceneManager.LoadScene(0); }, 40, new Color(0.08f, 0.06f, 0.04f));
            endPanel.SetActive(false);

            // menu
            menuPanel = Panel(canvas.transform, "menu", new Color(0.02f, 0.025f, 0.04f, 0.78f)).gameObject;
            Label(menuPanel.transform, "AYAZ", 170, new Vector2(0.5f, 0.74f), Vector2.zero, amber);
            Label(menuPanel.transform, T("İstanbul · karlı bir gece", "Istanbul · a snowy night"), 34, new Vector2(0.5f, 0.66f), Vector2.zero, new Color(1, 1, 1, 0.75f));
            Btn(menuPanel.transform, T("SERBEST MOD", "FREE MODE"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 120), amber, () => StartGame("free"), 42, new Color(0.08f, 0.06f, 0.04f));
            Label(menuPanel.transform, T("1923 dalga · ne kadar dayanabilirsin?", "1923 waves · how long can you last?"), 26, new Vector2(0.5f, 0.45f), Vector2.zero, new Color(1, 1, 1, 0.6f));
            Btn(menuPanel.transform, T("HİKÂYE · Bölüm 1: Tünel İstasyonu", "STORY · Chapter 1: Tünel Station"), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(820, 120), new Color(0.12f, 0.14f, 0.2f, 0.95f), () => PlayComic(true), 34);
            Label(menuPanel.transform, "Bir Mr. Anduv! yapımıdır.", 30, new Vector2(0.5f, 0.06f), Vector2.zero, new Color(1, 1, 1, 0.7f));
            menuPanel.SetActive(false);

            // language (asked on every launch)
            langPanel = Panel(canvas.transform, "lang", new Color(0.02f, 0.025f, 0.04f, 0.96f)).gameObject;
            Label(langPanel.transform, "AYAZ", 170, new Vector2(0.5f, 0.72f), Vector2.zero, amber);
            Label(langPanel.transform, "Dil seçin · Choose language", 38, new Vector2(0.5f, 0.58f), Vector2.zero, Color.white);
            Btn(langPanel.transform, "Türkçe", new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(460, 110), amber, () => PickLang("tr"), 42, new Color(0.08f, 0.06f, 0.04f));
            Btn(langPanel.transform, "English", new Vector2(0.5f, 0.39f), Vector2.zero, new Vector2(460, 110), amber, () => PickLang("en"), 42, new Color(0.08f, 0.06f, 0.04f));
            Label(langPanel.transform, "Bir Mr. Anduv! yapımıdır.", 30, new Vector2(0.5f, 0.06f), Vector2.zero, new Color(1, 1, 1, 0.7f));
        }

        void PickLang(string l)
        {
            Lang = l; Sfx.I.StartAmbience();
            // rebuild texts in the chosen language
            Destroy(canvas.gameObject); var es = FindObjectOfType<EventSystem>(); if (es) Destroy(es.gameObject);
            BuildUI(); langPanel.SetActive(false); menuPanel.SetActive(true); state = "menu";
        }

        // ================= comics =================
        string[][] comicPages; int comicI; bool comicIntro;
        void PlayComic(bool intro)
        {
            comicIntro = intro;
            comicPages = intro ? new[] {
                new[] { "phone", T("Üç yıl sonra. Selim aradı, sesi titriyordu: \"Kuzgun diye biri var. Gece yarısı, Tünel'de buluşalım. Kimseye söyleme.\"", "Three years later. Selim called, his voice shaking: \"There's someone called Kuzgun. Midnight, at Tünel. Tell no one.\"") },
                new[] { "hall", T("İstasyon gece kapalıydı. Kapının kilidi kırılmıştı. İçeride ışıklar titriyor, hava barut kokuyordu.", "The station was closed for the night. The lock was broken. Inside, the lights flickered and the air smelled of gunpowder.") } }
            : new[] {
                new[] { "selim", T("Selim'in avucunda oyma, eski bir taş vardı. Bir tamga. Arkasına tek kelime kazınmıştı: KUZGUN.", "In Selim's palm was an old carved stone. A tamga. One word was scratched on its back: KUZGUN.") },
                new[] { "tunnel", T("Sirenler yaklaşıyordu. Olay yerinde benden başka kimse yoktu. Tünelin karanlığına yürüdüm. Artık ben de avdım.", "Sirens were closing in. There was no one at the scene but me. I walked into the dark of the tunnel. Now I was the hunted one too.") } };
            comicI = -1; menuPanel.SetActive(false); hudPanel.SetActive(false); comicPanel.SetActive(true); state = "comic";
            NextPanel();
        }

        void NextPanel()
        {
            comicI++;
            if (comicI >= comicPages.Length)
            {
                comicPanel.SetActive(false);
                if (comicIntro) StartGame("story");
                else ShowEnd(T("BÖLÜM TAMAM", "CHAPTER COMPLETE"), T("Selim'in elindeki tamga ilk ipucun oldu. Sıradaki durak: Karaköy rıhtımı.", "The tamga in Selim's hand is your first lead. Next stop: the Karaköy docks."));
                return;
            }
            var tex = Resources.Load<Texture2D>("Comic/" + comicPages[comicI][0]);
            var sp = Resources.Load<Sprite>("Comic/" + comicPages[comicI][0]);
            if (sp == null && tex != null) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            comicImg.sprite = sp; comicText.text = comicPages[comicI][1];
        }

        void ShowEnd(string title, string body)
        {
            state = "end"; Time.timeScale = 1f; hudPanel.SetActive(false);
            endTitle.text = title; endBody.text = body; endPanel.SetActive(true);
        }

        // ================= start =================
        void StartGame(string m)
        {
            mode = m; state = "play"; menuPanel.SetActive(false); hudPanel.SetActive(true);
            var go = new GameObject("Ayaz"); player = go.AddComponent<Actor>(); player.Setup("ayaz", true);
            player.maxHp = player.hp = 100;
            var start = m == "story" ? G(0, 8.4f) : G(0, -14f);
            player.cc.enabled = false; go.transform.position = start; player.cc.enabled = true;
            player.yaw = 0; camYaw = 0;
            var key = new GameObject("key").AddComponent<Light>(); key.transform.SetParent(go.transform, false);
            key.type = LightType.Point; key.range = 2.8f; key.intensity = 2.2f; key.color = new Color(1f, 0.85f, 0.66f); key.transform.localPosition = new Vector3(0.6f, 2.3f, -1.2f);
            if (m == "story")
            {
                level.OpenGate("g_none");
                foreach (var s in new[] { new[] { -5.0f, 2.6f }, new[] { 4.2f, 2.2f }, new[] { -3.5f, 9.5f }, new[] { 4.8f, -6.0f }, new[] { 6.5f, -3.2f }, new[] { -0.6f, -8.4f } })
                    Spawn(G(s[0], s[1]), "thug", false);
                var sl = new GameObject("Selim"); selim = sl.AddComponent<Actor>(); selim.Setup("selim", false);
                selim.agent.enabled = false; sl.transform.position = G(-6.6f, -33.2f); selim.yaw = 120; sl.transform.rotation = Quaternion.Euler(0, 120, 0); selim.Die();
                foreach (var c in sl.GetComponents<Collider>()) c.enabled = false;
                stages = BuildStages(); stageI = 0; obj = T("Bilet salonunu geç", "Get through the ticket hall");
            }
            else
            {
                level.OpenGate("g_plat");
                obj = T("Dalgaları püskürt", "Hold off the waves"); wave = 0; NextWave();
            }
        }

        List<Stage> BuildStages()
        {
            return new List<Stage> {
                new Stage { t = "clear", obj = T("Peronda Selim'i bul", "Find Selim on the platform"), msg = T("Kepenk açıldı", "The shutter is open"), gate = "g_plat", cp = new Vector2(0, -8),
                    idle = new[] { new[] { -6.4f, -16.5f }, new[] { 7.0f, -18.5f }, new[] { -6.0f, -27.5f, 1 }, new[] { 7.2f, -30.0f }, new[] { 3.6f, -36.5f }, new[] { -3.2f, -21.0f } } },
                new Stage { t = "selim", obj = T("Pusuyu püskürt", "Fight off the ambush"), msg = T("Selim! Geç kaldım… Tuzak bu!", "Selim! I'm too late… It's a trap!"), bt = true, cp = new Vector2(-4.5f, -31),
                    wave = new[] { new[] { 0.6f, -40.5f }, new[] { -1.0f, -40.8f, 1 }, new[] { -7.0f, -12.5f }, new[] { 7.0f, -12.5f } } },
                new Stage { t = "clear", msg = T("Daha fazlası geliyor!", "More of them are coming!"),
                    wave = new[] { new[] { 0.0f, -40.5f }, new[] { 1.6f, -40.5f }, new[] { -6.5f, -39.5f }, new[] { 7.5f, -39.5f, 1 }, new[] { -0.6f, -12.0f } } },
                new Stage { t = "clear", msg = T("Daha fazlası geliyor!", "More of them are coming!"),
                    wave = new[] { new[] { -7.5f, -12.5f, 1 }, new[] { 7.5f, -12.5f }, new[] { 0.0f, -40.5f, 1 }, new[] { -4.0f, -39.0f }, new[] { 5.0f, -39.0f } } },
                new Stage { t = "clear", obj = T("Tünelden çık", "Get out through the tunnel"), msg = T("Tünel kepengi açıldı", "The tunnel shutter is open"), gate = "g_tun", mark = new Vector2(0.6f, -47), cp = new Vector2(0.6f, -36) } };
        }

        void Spawn(Vector3 p, string kind, bool alerted)
        {
            var go = new GameObject(kind); var a = go.AddComponent<Actor>(); a.kind = kind;
            go.transform.position = p;
            a.Setup(kind == "heavy" ? "heavy" : "thug", false);
            a.maxHp = a.hp = kind == "heavy" ? 110 : 65;
            if (a.agent.isOnNavMesh == false && NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) a.agent.Warp(hit.position);
            a.alerted = alerted; a.yaw = Random.Range(0, 360f); a.fireCd = Random.Range(1.2f, 2.4f);
            enemies.Add(a);
        }

        void NextWave()
        {
            wave++;
            int n = Mathf.Min(2 + wave, 9);
            Vector3[] doors = { G(0, -12), G(0, -40.5f), G(-7, -12.5f), G(7.5f, -39.5f), G(-6.5f, -39.5f) };
            for (int i = 0; i < n; i++) Spawn(doors[i % doors.Length] + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)), wave > 2 && i % 4 == 3 ? "heavy" : "thug", true);
        }

        // ================= update =================
        void Update()
        {
            float rdt = Time.unscaledDeltaTime, dt = Time.deltaTime;
            if (msgT > 0) { msgT -= rdt; if (msgT <= 0) msgText.text = ""; }
            if (state == "lang" || state == "menu" || state == "comic")
            {
                float a = Time.unscaledTime * 0.08f;
                cam.transform.position = new Vector3(Mathf.Sin(a) * 4f, 2.3f, 16f + Mathf.Cos(a) * 6f);
                cam.transform.rotation = Quaternion.Euler(8, 180 + Mathf.Sin(a * 0.7f) * 25f, 0);
                return;
            }
            if (state != "play") return;
            if (player.dead)
            {
                deadT += rdt;
                if (deadT > 2.5f)
                {
                    if (mode == "story" && checkpoint.HasValue) Respawn();
                    else ShowEnd(T("ÖLDÜN", "YOU DIED"), mode == "free" ? T("Dalga ", "Wave ") + wave + " · " + kills + T(" etkisiz", " down") : "");
                }
                UpdateCamera(rdt); return;
            }
            UpdatePlayer(dt, rdt);
            foreach (var e in enemies.ToArray()) UpdateEnemy(e, dt);
            UpdateFlow(rdt);
            UpdateCamera(rdt);
            UpdateHUD(rdt);
        }

        // ---------- input ----------
        int moveId = -2, lookId = -2; Vector2 moveStart, moveVec, lookLast;
        Vector2 ReadMove()
        {
            moveVec = Vector2.zero;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
                    if (!overUI && t.position.x < Screen.width * 0.5f && moveId == -2) { moveId = t.fingerId; moveStart = t.position; }
                    else if (!overUI && t.position.x >= Screen.width * 0.5f && lookId == -2) { lookId = t.fingerId; lookLast = t.position; }
                }
                if (t.fingerId == moveId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) moveId = -2;
                    else moveVec = Vector2.ClampMagnitude((t.position - moveStart) / (Screen.height * 0.07f), 1f);
                }
                if (t.fingerId == lookId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookId = -2;
                    else { camYaw += (t.position.x - lookLast.x) * 200f / Screen.width; camPitch = Mathf.Clamp(camPitch - (t.position.y - lookLast.y) * 80f / Screen.height, -5f, 40f); lookLast = t.position; }
                }
            }
            if (moveId == -2)
            {
                var k = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (k.sqrMagnitude > 0) moveVec = k.normalized;
                if (Input.touchCount == 0 && Input.GetMouseButton(1)) camYaw += Input.GetAxis("Mouse X") * 4f;
            }
            if (Input.GetKeyDown(KeyCode.Space)) Dive();
            if (Input.GetKeyDown(KeyCode.Q)) ToggleBT();
            if (Input.GetKeyDown(KeyCode.R)) Reload();
            if (Input.GetKeyDown(KeyCode.F)) DrinkTea();
            // stick visual
            if (moveId != -2)
            {
                stickBase.gameObject.SetActive(true);
                var scale = canvas.GetComponent<RectTransform>().rect.width / Screen.width;
                stickBase.anchoredPosition = moveStart * scale;
                stickKnob.anchoredPosition = moveVec * 70f;
            }
            else stickBase.gameObject.SetActive(false);
            return moveVec;
        }

        // ---------- player ----------
        float curSpeed, stepT;
        void UpdatePlayer(float dt, float rdt)
        {
            Vector2 mv = ReadMove();
            Vector3 f = Quaternion.Euler(0, camYaw, 0) * Vector3.forward, r = Quaternion.Euler(0, camYaw, 0) * Vector3.right;
            Vector3 dir = f * mv.y + r * mv.x;
            bool moving = dir.sqrMagnitude > 0.01f;
            float moveYaw = moving ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : player.yaw;

            // auto target: nearest visible enemy (not behind us while running)
            lockT = null; float best = 999f;
            foreach (var e in enemies)
            {
                if (e.dead) continue;
                float d = Vector3.Distance(e.transform.position, player.transform.position);
                if (d > 28f || d >= best) continue;
                Vector3 to = e.transform.position - player.transform.position;
                float ang = Mathf.Abs(Mathf.DeltaAngle(moveYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg));
                if (moving && ang > 100f) continue;
                if (!Visible(player.Head, e.Chest)) continue;
                best = d; lockT = e;
            }
            float face = moveYaw;
            if (lockT != null) { Vector3 to = lockT.transform.position - player.transform.position; face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; }
            player.yaw = Mathf.LerpAngle(player.yaw, face, Mathf.Min(1f, rdt * (lockT != null ? 14f : 10f)));

            // camera swings behind when running, unless the player steers it
            if (lookId == -2 && moving && Mathf.Abs(Mathf.DeltaAngle(moveYaw, camYaw)) < 125f)
                camYaw = Mathf.LerpAngle(camYaw, player.yaw, Mathf.Min(1f, rdt * 2.2f));
            if (lockT != null && lookId == -2) camYaw = Mathf.LerpAngle(camYaw, player.yaw, Mathf.Min(1f, rdt * 3f));

            Vector3 vel = Vector3.zero; float speed = 0;
            if (diveT >= 0)
            {
                diveT += dt; vel = diveDir * Mathf.Lerp(7f, 3f, diveT / 0.75f);
                if (diveT > 0.85f) { diveT = -1f; if (!btOn) { SetTimeScale(1f); Sfx.I.SlowMo(false); } }
            }
            else if (moving)
            {
                float rel = Mathf.Abs(Mathf.DeltaAngle(moveYaw, player.yaw));
                speed = (lockT != null ? 3.8f : 4.8f) * Mathf.Min(1f, mv.magnitude * 1.1f) * (rel > 110f ? 0.7f : 1f);
                vel = dir.normalized * speed;
            }
            curSpeed = Mathf.Lerp(curSpeed, speed, dt * 10f);
            if (curSpeed > 0.5f) { stepT -= dt * curSpeed / 2.2f; if (stepT <= 0) { stepT = 0.5f; Sfx.I.Play("step", 0.35f, Random.Range(0.85f, 1.1f)); } }
            player.cc.Move((vel + Vector3.down * 4f) * dt);
            player.Animate(curSpeed, lockT != null || reloadT >= 0 ? 1f : 0f, dt);

            // fire (auto)
            player.fireCd -= btOn ? rdt * 0.55f : dt;
            if (reloadT >= 0) { reloadT += dt; if (reloadT > 1.4f) { reloadT = -1; mag = MagSize; } }
            else if (lockT != null && player.fireCd <= 0f && Mathf.Abs(Mathf.DeltaAngle(player.yaw, face)) < 14f)
            {
                if (mag <= 0) Reload();
                else Shoot(player, lockT.Chest + Random.insideUnitSphere * 0.12f, true);
            }
            // bullet time drain / regen
            if (btOn) { bt -= rdt * 12f; if (bt <= 0) { bt = 0; ToggleBT(); } }
            else bt = Mathf.Min(100f, bt + rdt * 1.6f);
            if (player.hp < 35 && tea > 0) DrinkTea();
            // marker
            if (marker.HasValue && endT <= 0 && Vector3.Distance(player.transform.position, marker.Value) < 1.6f) endT = 0.01f;
        }

        bool Visible(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return !Physics.Raycast(from, d.normalized, d.magnitude - 0.4f, 1, QueryTriggerInteraction.Ignore);
        }

        void SetTimeScale(float s) { Time.timeScale = s; Time.fixedDeltaTime = 0.02f * s; }

        void ToggleBT()
        {
            if (state != "play") return;
            if (!btOn && bt < 10f) return;
            btOn = !btOn; SetTimeScale(btOn ? 0.3f : 1f); Sfx.I.SlowMo(btOn);
        }

        void Dive()
        {
            if (state != "play" || diveT >= 0 || player.dead) return;
            Vector3 f = Quaternion.Euler(0, camYaw, 0) * Vector3.forward, r = Quaternion.Euler(0, camYaw, 0) * Vector3.right;
            Vector3 d = f * moveVec.y + r * moveVec.x; if (d.sqrMagnitude < 0.01f) d = Quaternion.Euler(0, player.yaw, 0) * Vector3.back;
            diveDir = d.normalized; diveT = 0f;
            if (player.anim) player.anim.SetTrigger("Dive");
            if (bt > 5f && !btOn) { SetTimeScale(0.35f); Sfx.I.SlowMo(true); }
        }

        void Reload() { if (reloadT < 0 && mag < MagSize && state == "play") { reloadT = 0; Sfx.I.Play("reload", 0.8f); if (player.anim) player.anim.SetTrigger("Reload"); } }

        void DrinkTea()
        {
            if (tea <= 0 || player.hp >= player.maxHp || state != "play") return;
            tea--; Sfx.I.Play("tea", 0.9f); player.hp = Mathf.Min(player.maxHp, player.hp + 45); Msg(T("Bir çay iyi geldi", "A glass of tea helped"));
        }

        // ---------- shooting ----------
        void Shoot(Actor a, Vector3 target, bool isPlayer)
        {
            a.fireCd = isPlayer ? 0.32f : Random.Range(0.9f, 1.6f);
            if (isPlayer) { mag--; Sfx.I.Play("shot", 0.9f); } else Sfx.I.At("eshot", a.transform.position, 1f);
            if (a.anim) a.anim.SetTrigger("Fire");
            Vector3 from = a.muzzle != null ? a.muzzle.position : a.Chest;
            Vector3 dir = (target - from).normalized;
            float spread = isPlayer ? 0.01f : (btOn || diveT >= 0 ? 0.16f : 0.07f);
            dir = (dir + Random.insideUnitSphere * spread).normalized;
            Vector3 end = from + dir * 60f;
            int mask = 1 | (isPlayer ? (1 << 9) : (1 << 8));
            if (Physics.Raycast(from, dir, out var hit, 60f, mask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var target2 = hit.collider.GetComponentInParent<Actor>();
                if (target2 != null && !target2.dead && target2 != a) { Sfx.I.At("hit", hit.point, 0.8f); Damage(target2, isPlayer ? 34f : (a.kind == "heavy" ? 9f : 7f), dir); }
                else if (Random.value < 0.3f) Sfx.I.At("ric", hit.point, 0.6f);
            }
            Tracer(from, end, isPlayer);
        }

        void Damage(Actor t, float d, Vector3 dir)
        {
            if (t.isPlayer)
            {
                if (btOn || diveT >= 0) d *= 0.5f;
                t.hp -= d; hurtT = 0.45f;
                if (t.hp <= 0) { t.hp = 0; t.Die(); deadT = 0; SetTimeScale(0.4f); btOn = false; }
                return;
            }
            t.hp -= d; t.alerted = true;
            if (t.hp <= 0)
            {
                t.Die(); kills++; Sfx.I.At("thud", t.transform.position, 0.8f); bt = Mathf.Min(100f, bt + 22f);
                Destroy(t.gameObject, mode == "free" ? 8f : 60f);
            }
        }

        void Tracer(Vector3 a, Vector3 b, bool isPlayer)
        {
            var go = new GameObject("tracer"); var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b); lr.startWidth = 0.025f; lr.endWidth = 0.01f;
            var m = new Material(Level.Mat("Emissive")); m.SetColor("_EmissionColor", (isPlayer ? new Color(1f, 0.8f, 0.4f) : new Color(1f, 0.5f, 0.3f)) * 4f);
            lr.sharedMaterial = m; lr.shadowCastingMode = ShadowCastingMode.Off;
            var fl = new GameObject("flash").AddComponent<Light>(); fl.transform.position = a; fl.type = LightType.Point; fl.range = 4f; fl.intensity = 6f; fl.color = new Color(1f, 0.75f, 0.4f);
            Destroy(go, 0.06f); Destroy(fl.gameObject, 0.05f);
        }

        // ---------- enemies ----------
        void UpdateEnemy(Actor e, float dt)
        {
            if (e == null || e.dead) return;
            Vector3 to = player.transform.position - e.transform.position; float dist = to.magnitude;
            bool sees = dist < 24f && Visible(e.Head, player.Chest);
            if (!e.alerted && sees) e.alerted = true;
            float speed = 0;
            if (e.alerted && e.agent != null && e.agent.isOnNavMesh)
            {
                bool hold = sees && dist < 11f;
                e.agent.isStopped = hold;
                if (!hold) { e.agent.SetDestination(player.transform.position); speed = e.agent.velocity.magnitude; }
                Vector3 look = hold || e.agent.velocity.sqrMagnitude < 0.05f ? to : e.agent.velocity;
                e.yaw = Mathf.LerpAngle(e.yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, dt * 8f);
                if (sees)
                {
                    e.fireCd -= dt;
                    if (e.fireCd <= 0) Shoot(e, player.Chest, false);
                }
            }
            e.Animate(speed, e.alerted && sees ? 1f : 0f, dt);
        }

        // ---------- flow ----------
        int Alive() { int n = 0; foreach (var e in enemies) if (e != null && !e.dead) n++; return n; }

        void UpdateFlow(float rdt)
        {
            if (mode == "free")
            {
                if (Alive() == 0) { Msg(T("Dalga ", "Wave ") + (wave + 1)); NextWave(); }
                return;
            }
            if (stageI < stages.Count)
            {
                var s = stages[stageI]; bool go = false;
                if (s.t == "clear") go = Alive() == 0;
                else if (s.t == "selim") go = selim != null && Vector3.Distance(player.transform.position, selim.transform.position) < 3.4f;
                if (go)
                {
                    stageI++;
                    if (s.msg != null) Msg(s.msg);
                    if (s.obj != null) obj = s.obj;
                    if (s.bt) bt = 100f;
                    if (s.gate != null) { level.OpenGate(s.gate); Sfx.I.Play("gate", 0.9f); }
                    if (s.idle != null) foreach (var w in s.idle) Spawn(G(w[0], w[1]), w.Length > 2 ? "heavy" : "thug", false);
                    if (s.wave != null) foreach (var w in s.wave) Spawn(G(w[0], w[1]), w.Length > 2 ? "heavy" : "thug", true);
                    if (s.mark.HasValue) { marker = G(s.mark.Value.x, s.mark.Value.y); ShowMarker(marker.Value); }
                    if (s.cp.HasValue) checkpoint = G(s.cp.Value.x, s.cp.Value.y);
                }
            }
            if (endT > 0)
            {
                endT += rdt;
                if (endT > 1.0f && !won) { won = true; SetTimeScale(1f); state = "comicEnd"; hudPanel.SetActive(false); PlayComic(false); }
            }
        }

        void ShowMarker(Vector3 p)
        {
            markerGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(markerGo.GetComponent<Collider>());
            markerGo.transform.position = p + Vector3.up * 0.02f; markerGo.transform.localScale = new Vector3(1.6f, 0.01f, 1.6f);
            var m = new Material(Level.Mat("Emissive")); m.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.2f) * 3f); markerGo.GetComponent<Renderer>().sharedMaterial = m;
        }

        void Respawn()
        {
            Vector3 p = checkpoint.Value;
            Destroy(player.gameObject);
            var go = new GameObject("Ayaz"); player = go.AddComponent<Actor>(); player.Setup("ayaz", true);
            player.cc.enabled = false; go.transform.position = p; player.cc.enabled = true;
            player.yaw = camYaw; deadT = 0; SetTimeScale(1f); btOn = false; bt = Mathf.Max(bt, 50f); mag = MagSize; tea = Mathf.Max(tea, 1); diveT = -1;
            foreach (var e in enemies)
            {
                if (e == null || e.dead || Vector3.Distance(e.transform.position, p) > 7f) continue;
                Vector3 away = e.transform.position - p; away.y = 0;
                if (NavMesh.SamplePosition(p + away.normalized * 8f, out var hit, 4f, NavMesh.AllAreas)) e.agent.Warp(hit.position);
            }
            Msg(T("Kontrol noktası", "Checkpoint"));
        }

        void Msg(string s) { msgText.text = s; msgT = 2.6f; }

        // ---------- camera ----------
        void UpdateCamera(float rdt)
        {
            Transform p = player.transform;
            Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0);
            Vector3 right = rot * Vector3.right;
            Vector3 head = p.position + Vector3.up * 1.62f;
            float side = lockT != null ? 0.4f : 0.15f;
            if (Physics.Raycast(head, right, out var hr, side + 0.5f, 1)) side = Mathf.Max(0f, hr.distance - 0.5f);
            Vector3 pivot = head + right * side;
            Vector3 back = rot * Vector3.back;
            float want = lockT != null ? 2.5f : 3.1f;
            if (Physics.SphereCast(pivot, 0.25f, back, out var hit, want, 1, QueryTriggerInteraction.Ignore)) want = Mathf.Max(0.7f, hit.distance - 0.05f);
            camDist = want < camDist ? want : Mathf.Lerp(camDist, want, rdt * 2.5f);
            // tight spot: rise above the shoulder instead of pushing into his back
            float tight = Mathf.Clamp01((1.5f - camDist) / 0.8f);
            cam.transform.position = pivot + back * camDist + Vector3.up * (0.45f * tight);
            if (tight > 0) rot = Quaternion.Euler(camPitch + 12f * tight, camYaw, 0);
            cam.transform.rotation = rot;
            bool portrait = Screen.height > Screen.width;
            cam.fieldOfView = portrait ? 78f : 60f;
        }

        // ---------- HUD ----------
        void UpdateHUD(float rdt)
        {
            hpFill.fillAmount = player.hp / player.maxHp;
            btFill.fillAmount = bt / 100f;
            ammoText.text = (reloadT >= 0 ? "…" : mag.ToString()) + "  " + T("ÇAY ", "TEA ") + tea;
            waveText.text = mode == "free" ? T("Dalga ", "Wave ") + wave + "/1923 · " + kills : kills + T(" etkisiz", " down");
            objText.text = obj;
            hurtT = Mathf.Max(0, hurtT - rdt);
            hurtImg.color = new Color(0.6f, 0.02f, 0.02f, hurtT * 0.5f);
            if (colorAdj != null) colorAdj.saturation.value = Mathf.Lerp(colorAdj.saturation.value, btOn || diveT >= 0 ? -92f : -45f, rdt * 6f);
            if (vignette != null) vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, btOn ? 0.55f : 0.36f, rdt * 6f);
        }
    }
}
