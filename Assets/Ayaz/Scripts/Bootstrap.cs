using UnityEngine;
using UnityEngine.UI;

namespace Ayaz
{
    // Builds the whole first test scene from code, so no scene needs to be authored in the editor.
    public class Bootstrap : MonoBehaviour
    {
        public static string Lang = "tr";
        Font font;
        GameObject langPanel;
        GameObject player;

        void Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildWorld();
            BuildUI();
        }

        static Material baseMat;
        static Material Mat(Color c, float smooth = 0.2f)
        {
            if (baseMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = tmp.GetComponent<Renderer>().sharedMaterial; Destroy(tmp);
            }
            var m = new Material(baseMat);
            m.color = c; m.SetFloat("_Glossiness", smooth);
            return m;
        }

        GameObject Box(Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.position = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        void BuildWorld()
        {
            RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.3f);
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(0.06f, 0.07f, 0.1f); RenderSettings.fogDensity = 0.02f;

            var camGo = new GameObject("Main Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.06f, 0.1f);
            cam.fieldOfView = 60f; camGo.tag = "MainCamera";

            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional; moon.color = new Color(0.6f, 0.68f, 0.9f); moon.intensity = 0.5f;
            moon.shadows = LightShadows.Soft; moon.transform.rotation = Quaternion.Euler(50, 130, 0);

            Box(new Vector3(0, -0.1f, 0), new Vector3(40, 0.2f, 40), Mat(new Color(0.35f, 0.35f, 0.37f)));
            var cont = new[] { new Color(0.6f, 0.18f, 0.12f), new Color(0.16f, 0.4f, 0.48f), new Color(0.7f, 0.5f, 0.16f) };
            for (int i = 0; i < 9; i++)
            {
                float x = -12 + (i % 3) * 12, z = -12 + (i / 3) * 12;
                Box(new Vector3(x, 1.3f, z), new Vector3(2.44f, 2.6f, 6f), Mat(cont[i % 3], 0.35f));
            }
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Lamp" + i).AddComponent<Light>();
                l.type = LightType.Spot; l.color = new Color(1f, 0.66f, 0.34f); l.intensity = 6f; l.range = 20f; l.spotAngle = 70f;
                l.shadows = i < 2 ? LightShadows.Soft : LightShadows.None;
                l.transform.position = new Vector3(-9 + i * 6, 8, -6 + (i % 2) * 12); l.transform.rotation = Quaternion.Euler(90, 0, 0);
            }

            player = new GameObject("Ayaz");
            player.transform.position = new Vector3(0, 0, 14);
            var cc = player.AddComponent<CharacterController>();
            cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.8f; cc.radius = 0.32f;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(player.transform, false); body.transform.localPosition = new Vector3(0, 0.9f, 0);
            body.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.2f, 0.24f, 0.34f), 0.4f);
            var pc = player.AddComponent<PlayerController>();
            var fc = camGo.AddComponent<FollowCamera>(); fc.target = player.transform; pc.cam = fc;
        }

        Text Label(Transform parent, string s, int size, Vector2 anchor, Vector2 pos, Color c)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c;
            t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(600, 60);
            return t;
        }

        void BuildUI()
        {
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            var cv = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = cv.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.matchWidthOrHeight = 0.5f;
            Label(cv.transform, "Bir Mr. Anduv! yapımıdır.", 30, new Vector2(0.5f, 0f), new Vector2(0, 60), new Color(1, 1, 1, 0.75f));

            // language question on every launch
            langPanel = new GameObject("Lang", typeof(RectTransform), typeof(Image));
            langPanel.transform.SetParent(cv.transform, false);
            var lrt = (RectTransform)langPanel.transform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            langPanel.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.94f);
            Label(langPanel.transform, "AYAZ", 120, new Vector2(0.5f, 0.68f), Vector2.zero, new Color(1f, 0.72f, 0.3f));
            Label(langPanel.transform, "Dil seçin · Choose language", 36, new Vector2(0.5f, 0.56f), Vector2.zero, Color.white);
            Btn(langPanel.transform, "Türkçe", new Vector2(0.5f, 0.46f), () => Pick("tr"));
            Btn(langPanel.transform, "English", new Vector2(0.5f, 0.38f), () => Pick("en"));
            Label(langPanel.transform, "Bir Mr. Anduv! yapımıdır.", 30, new Vector2(0.5f, 0.1f), Vector2.zero, new Color(1, 1, 1, 0.7f));
            player.GetComponent<PlayerController>().enabled = false;
        }

        void Btn(Transform parent, string s, Vector2 anchor, UnityEngine.Events.UnityAction a)
        {
            var go = new GameObject(s, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new Vector2(420, 96);
            go.GetComponent<Image>().color = new Color(1f, 0.7f, 0.28f, 0.95f);
            go.GetComponent<Button>().onClick.AddListener(a);
            var t = Label(go.transform, s, 40, new Vector2(0.5f, 0.5f), Vector2.zero, new Color(0.08f, 0.06f, 0.04f));
        }

        void Pick(string l)
        {
            Lang = l; langPanel.SetActive(false);
            player.GetComponent<PlayerController>().enabled = true;
        }
    }
}
