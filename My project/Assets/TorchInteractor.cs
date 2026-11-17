using UnityEngine;

public class TorchInteractor : MonoBehaviour
{
    public float range = 3f;
    public KeyCode key = KeyCode.E;

    void Update()
    {
        if (!Input.GetKeyDown(key)) return;
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, range))
        {
            var stand = hit.collider.GetComponentInParent<TorchStand>();
            if (stand != null) PuzzleManager.Instance.OnTorchPressed(stand);
        }
    }
}
