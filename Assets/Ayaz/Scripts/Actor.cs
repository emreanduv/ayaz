using UnityEngine;
using UnityEngine.AI;

namespace Ayaz
{
    // A character (Ayaz or an enemy): model, animator, pistol in the right hand, health.
    public class Actor : MonoBehaviour
    {
        public float hp = 100, maxHp = 100;
        public bool dead, isPlayer, alerted;
        public Animator anim;
        public Transform gun, muzzle;
        public NavMeshAgent agent;
        public CharacterController cc;
        public float aimWeight, fireCd, burstLeft;
        public float yaw;
        public string kind = "thug";
        Transform hand;

        // Procedural pistol: barrel along +Z, grip down. Reliable orientation and size on every character.
        static Material gunMetal, gunGrip;
        static void Part(Transform p, Vector3 pos, Vector3 size, Material m, Vector3 rot)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = size; g.transform.localEulerAngles = rot;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static void BuildPistol(Transform holder)
        {
            if (gunMetal == null) { gunMetal = Level.Flat(new Color(0.32f, 0.33f, 0.35f), 0.8f, 0.9f); gunGrip = Level.Flat(new Color(0.16f, 0.12f, 0.09f), 0.35f, 0f); }
            Part(holder, new Vector3(0, 0.035f, 0.06f), new Vector3(0.032f, 0.034f, 0.2f), gunMetal, Vector3.zero);      // slide
            Part(holder, new Vector3(0, 0.012f, 0.05f), new Vector3(0.028f, 0.02f, 0.15f), gunMetal, Vector3.zero);      // frame
            Part(holder, new Vector3(0, -0.04f, -0.015f), new Vector3(0.03f, 0.1f, 0.045f), gunGrip, new Vector3(-14, 0, 0)); // grip
            Part(holder, new Vector3(0, -0.008f, 0.03f), new Vector3(0.006f, 0.025f, 0.04f), gunMetal, Vector3.zero);    // trigger guard
        }

        public void Setup(string look, bool player)
        {
            isPlayer = player;
            var prefab = Resources.Load<GameObject>("Chars/" + look);
            var model = Instantiate(prefab, transform);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.GetComponentInChildren<Animator>();
            hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            gun = new GameObject("gunHolder").transform;
            gun.SetParent(transform, false);
            BuildPistol(gun);
            gun.localScale = Vector3.one * 1.35f;
            muzzle = new GameObject("muzzle").transform; muzzle.SetParent(gun, false); muzzle.localPosition = new Vector3(0, 0.035f, 0.17f);
            if (player)
            {
                cc = gameObject.AddComponent<CharacterController>();
                cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.8f; cc.radius = 0.32f; cc.stepOffset = 0.3f;
            }
            else
            {
                var col = gameObject.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0, 0.9f, 0); col.height = 1.8f; col.radius = 0.35f;
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f; agent.height = 1.8f; agent.speed = 2.6f; agent.angularSpeed = 540; agent.acceleration = 12; agent.stoppingDistance = 0.5f;
                agent.updateRotation = false;
            }
            gameObject.layer = player ? 8 : 9;
        }

        public Vector3 Chest => transform.position + Vector3.up * 1.35f;
        public Vector3 Head => transform.position + Vector3.up * 1.62f;

        public void Animate(float speed, float aim, float dt)
        {
            if (anim == null) return;
            anim.SetFloat("Speed", speed, 0.1f, dt);
            aimWeight = Mathf.MoveTowards(aimWeight, aim, dt * 6f);
            anim.SetBool("Aiming", aim > 0.5f);
            anim.SetLayerWeight(1, 1f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        void LateUpdate()
        {
            if (gun == null) return;
            if (dead) { gun.gameObject.SetActive(false); return; }
            if (hand != null)
            {
                gun.position = hand.position + transform.forward * 0.03f + Vector3.up * 0.01f;
                // aiming: barrel along the character's forward; otherwise follow the hand loosely
                Quaternion aimRot = Quaternion.LookRotation(transform.forward, Vector3.up);
                gun.rotation = aimRot * Quaternion.Euler(Mathf.Lerp(35f, 0f, aimWeight), 0, 0);
            }
        }

        public void Die()
        {
            if (dead) return;
            dead = true;
            if (anim != null) { anim.SetLayerWeight(1, 0); anim.SetBool("Dead", true); }
            if (agent != null) { agent.isStopped = true; agent.enabled = false; }
            var col = GetComponent<Collider>(); if (col != null && !isPlayer) col.enabled = false;
        }
    }
}
