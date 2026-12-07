using System;
using TMPro;
using UnityEngine;

public class ClockText : MonoBehaviour
{
    TMP_Text label;

    void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    void Update()
    {
        label.text = DateTime.Now.ToString("MM/dd/yy  HH:mm:ss");
    }
}