using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Side-view camera that keeps both fighters in frame (the fight reads as 2D).</summary>
    public class SideCamera : MonoBehaviour
    {
        [SerializeField] private Transform fighterA;
        [SerializeField] private Transform fighterB;
        [SerializeField] private float baseDistance = 6.6f;
        [SerializeField] private float extraPerSeparation = 0.85f;
        [SerializeField] private float height = 1.9f;
        [SerializeField] private float minDistance = 4.6f;
        [SerializeField] private float maxDistance = 12f;
        [SerializeField] private float followSpeed = 2.6f;
        [SerializeField] private float lookHeight = 1.15f;
        [SerializeField] private float boundsX = 3.6f;

        private Camera cam;

        private void Start()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
        }

        public void SetFighters(Transform a, Transform b)
        {
            fighterA = a;
            fighterB = b;
        }

        private void LateUpdate()
        {
            if (cam == null) return;
            Vector3 mid;
            float sep;
            if (fighterA != null && fighterB != null)
            {
                mid = (fighterA.position + fighterB.position) * 0.5f;
                sep = Mathf.Abs(fighterA.position.x - fighterB.position.x);
            }
            else if (fighterA != null)
            {
                mid = fighterA.position;
                sep = 2f;
            }
            else
            {
                mid = Vector3.zero;
                sep = 2f;
            }

            float dist = Mathf.Lerp(baseDistance, baseDistance + extraPerSeparation * 4f, Mathf.Clamp01((sep - 2f) / 4f));
            dist = Mathf.Clamp(dist, minDistance, maxDistance);

            Vector3 desired = new Vector3(Mathf.Clamp(mid.x, -boundsX, boundsX), mid.y + height, mid.z - dist);
            cam.transform.position = Vector3.Lerp(cam.transform.position, desired, Time.deltaTime * followSpeed);
            cam.transform.LookAt(new Vector3(desired.x, mid.y + lookHeight, mid.z));
        }
    }
}
