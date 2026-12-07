using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Kamera mengikuti pemain dengan halus (map stage 1 sudah lebih besar dari layar).
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public string targetTag = "Player";
        public float smoothTime = 0.12f;
        public Vector2 offset = new Vector2(0f, 0.3f);

        Vector3 vel;

        void LateUpdate()
        {
            if (target == null)
            {
                var go = GameObject.FindGameObjectWithTag(targetTag);
                if (go == null) return;
                target = go.transform;
                transform.position = Goal();
            }
            transform.position = Vector3.SmoothDamp(transform.position, Goal(), ref vel, smoothTime);
        }

        Vector3 Goal()
        {
            return new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        }
    }
}
