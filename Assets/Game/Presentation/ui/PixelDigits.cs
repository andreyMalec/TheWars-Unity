using System;
using System.Linq;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

public class PixelDigits : MonoBehaviour {
    [SerializeField] private int maxLength = 5;
    [SerializeField] private Sprite[] digits;
    [SerializeField] private string value;
    private Image[] _images = Array.Empty<Image>();

    private void Awake() {
        _images = new Image[maxLength];
        if (transform.childCount != maxLength) {
            for (int i = transform.childCount - 1; i >= 0; i--) {
                Destroy(transform.GetChild(i).gameObject);
            }

            for (int i = _images.Length - 1; i >= 0; i--) {
                _images[i] = new GameObject("Digit" + i).AddComponent<Image>();
                _images[i].transform.SetParent(transform);
                _images[i].transform.localScale = Vector3.one;
                _images[i].preserveAspect = true;
            }
        } else {
            for (int i = _images.Length - 1; i >= 0; i--) {
                _images[i] = transform.GetChild(i).GetComponent<Image>();
            }
        }

        Set(value);
    }

    public void Set(int value) {
        Set(value.ToString());
    }

    public void Set(string value) {
        this.value = value;
        var d = value.ToCharArray();
        for (int i = 0; i < _images.Length; i++) {
            if (i < d.Length) {
                int digit = d[d.Length - 1 - i] - '0';
                if (digit >= 0 && digit < digits.Length) {
                    _images[i].sprite = digits[digit];
                } else {
                    _images[i].sprite = digits.Last();
                }
            } else {
                _images[i].sprite = digits.Last();
            }
        }
    }
}