using UnityEngine;
using UnityEngine.UI;

public class ChangeImageOnKeyPress : MonoBehaviour
{
    public Sprite[] images; // Sprites to cycle through
    private int currentIndex = 0;

    private Image imageComponent;

    void Start()
    {
        imageComponent = GetComponent<Image>();
    }

    void Update()
    {
        if (imageComponent == null || images == null || images.Length == 0)
            return;

        // Cycle to the next image with V
        if (GameInput.IntelViewPressed)
        {
            currentIndex = (currentIndex + 1) % images.Length;
            imageComponent.sprite = images[currentIndex];
        }
    }
}
