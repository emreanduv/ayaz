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
        static GameObject pistolPrefab;

        public void Setup(string look, bool player)
        {
            isPlayer = player;
            var prefab = Resources.Load<GameObject>("Chars/" + look);
            var model = Instantiate(prefab, transform);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.GetComponentInChildren<Animator>();
            hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (pistolPrefab == null) pistolPrefab = Resources.Load<GameObject>("Chars/Pistol_1");
            gun = new GameObject("gunHolder").transform;
            gun.SetParent(transform, false);
            if (pistolPrefab != null)
            {
                var g = Instantiate(pistolPrefab, gun);
                // normalise the model: longest axis becomes the barrel (+z), length ~0.22 m
                var rs = g.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    Vector3 s = b.size; float L = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                    g.transform.localScale = Vector3.one * (0.22f / Mathf.Max(0.001f, L));
                    if (s.x >= s.y && s.x >= s.z) g.transform.localRotation = Quaternion.Euler(0, -90, 0);
                    else if (s.y >= s.x && s.y >= s.z) g.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    var b2 = rs[0].bounds; foreach (var r in rs) b2.Encapsulate(r.bounds);
                    g.transform.position += gun.position - b2.center;
                }
                foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            muzzle = new GameObject("muzzle").transform; muzzle.SetParent(gun, false); muzzle.localPosition = new Vector3(0, 0.03f, 0.13f);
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
            anim.SetLayerWeight(1, aimWeight);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        void LateUpdate()
        {
            if (gun == null) return;
            if (dead) { gun.gameObject.SetActive(false); return; }
            if (hand != null)
            {
                gun.position = hand.position + transform.forward * 0.06f;
                // aiming: barrel along the character's forward; otherwise follow the hand loosely
                Quaternion aimRot = Quaternion.LookRotation(transform.forward, Vector3.up);
                gun.rotation = aimWeight > 0.4f ? aimRot : hand.rotation * Quaternion.Euler(0, 90, 0);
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
