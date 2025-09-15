using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

namespace ArcadeBP
{
    public class UiButton_Abp : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool isPressed;
        public float value;
        public float smoothness = 0.1f; // Speed of the value change

        private void Start()
        {
            value = 0f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            isPressed = true;
            StopAllCoroutines(); // Stop any ongoing smooth value change
            StartCoroutine(IncreaseValue());
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
            StopAllCoroutines(); // Stop any ongoing smooth value change
            StartCoroutine(DecreaseValue());
        }

        private IEnumerator IncreaseValue()
        {
            while (isPressed && value < 1f)
            {
                value = Mathf.Clamp01(value + smoothness * Time.deltaTime);
                yield return null;
            }
        }

        private IEnumerator DecreaseValue()
        {
            while (!isPressed && value > 0f)
            {
                value = Mathf.Clamp01(value - smoothness * Time.deltaTime);
                yield return null;
            }
        }
    }
}
