using UnityEngine;

public class ToroOleSensor : MonoBehaviour
{
    private ToroController toro;

    public void Initialize(ToroController controller)
    {
        toro = controller;
    }

    private void Awake()
    {
        if (toro == null)
            toro = GetComponentInParent<ToroController>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (toro == null)
            return;

        ToreroController player = other.GetComponentInParent<ToreroController>();
        if (player != null)
            toro.TryAwardOle(player);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (toro == null)
            return;

        ToreroController player = other.GetComponentInParent<ToreroController>();
        if (player != null)
            toro.ReleaseOlePass(player);
    }
}
