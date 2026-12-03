using UnityEngine;

public class Pickup : MonoBehaviour
{
    [SerializeField] private ParticleSystem pickupParticles;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            Instantiate(pickupParticles, transform.position, Quaternion.identity);
            LivesCounter.instance.PlayRandomClip("PickupSound");
            LivesCounter.instance.AddLife();
            Destroy(gameObject);
        }
    }
}
