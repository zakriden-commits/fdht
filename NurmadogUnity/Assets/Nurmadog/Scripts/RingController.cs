using UnityEngine;

namespace Nurmadog
{
    /// <summary>Office ring: ropes, floor, and a slow camera that keeps both fighters in frame.</summary>
    public class RingController : MonoBehaviour
    {
        [SerializeField] private Transform fighterA;
        [SerializeField] private Transform fighterB;
        [SerializeField] private float baseDistance = 7.2f;
        [SerializeField] private float margin = 2.6f;
        [SerializeField] private float height = 1.9f;
        [SerializeField] private float minDistance = 4.5f;
        [SerializeField] private float maxDistance = 13f;
        [SerializeField] private float followSpeed = 3f;
        [SerializeField] private float boundsX = 4.4f;

        private Camera cam;

        private void Start()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
        }

        private void LateUpdate()
        {
            if (fighterA == null || fighterB == null || cam == null) return;

            Vector3 mid = (fighterA.position + fighterB.position) * 0.5f;
            float sep = Mathf.Abs(fighterA.position.x - fighterB.position.x);
            float dist = Mathf.Lerp(baseDistance, baseDistance + margin, Mathf.Clamp01((sep - 2f) / 5f));
            dist = Mathf.Clamp(dist, minDistance, maxDistance);

            Vector3 desired = new Vector3(mid.x, mid.y + height, mid.z - dist);
            desired.x = Mathf.Clamp(desired.x, -boundsX, boundsX);
            cam.transform.position = Vector3.Lerp(cam.transform.position, desired, Time.deltaTime * followSpeed);
            cam.transform.LookAt(new Vector3(mid.x, mid.y + 1.15f, mid.z));
        }
    }
}
