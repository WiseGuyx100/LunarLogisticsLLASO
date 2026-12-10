using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RobotCameraApp : MonoBehaviour
{
    [Header("Desktop pieces")]
    public GameObject mainPanels;   // the Main object
    public GameObject robotApp;     // the RobotApp object
    public Button openButton;       // Button1
    public Button backButton;       // BackButton

    [Header("Fade groups")]
    public CanvasGroup mainGroup;   // Canvas Group on Main
    public CanvasGroup appGroup;    // Canvas Group on RobotApp

    [Header("Robots (same order as the buttons)")]
    public string[] robotNames = { "CHARLIE", "DELTA", "ECHO", "FOXTROT", "HOTEL" };
    public Button[] robotButtons;

    [Header("Camera view")]
    public TMP_Text cameraTitle;
    public TMP_Text cameraText;

    [Header("Animation")]
    public float fadeOutTime = 0.2f;
    public float fadeInTime = 0.3f;
    [Range(0.5f, 1f)] public float startScale = 0.95f;

    bool isAnimating = false;

    void Awake()
    {
        openButton.onClick.AddListener(OpenApp);
        backButton.onClick.AddListener(CloseApp);

        int count = Mathf.Min(robotNames.Length, robotButtons.Length);
        for (int i = 0; i < count; i++)
        {
            int index = i; // needed so each button remembers its own number
            robotButtons[i].GetComponentInChildren<TMP_Text>().text = "[ " + robotNames[i] + " ]";
            robotButtons[i].onClick.AddListener(() => ShowCamera(index));
        }
    }

    // Every time the desktop appears, start with the app closed (no animation)
    void OnEnable()
    {
        StopAllCoroutines();
        isAnimating = false;

        robotApp.SetActive(false);
        appGroup.alpha = 1f;
        robotApp.transform.localScale = Vector3.one;

        mainPanels.SetActive(true);
        mainGroup.alpha = 1f;
    }

    void OpenApp()
    {
        if (isAnimating) return;
        StartCoroutine(OpenRoutine());
    }

    void CloseApp()
    {
        if (isAnimating) return;
        StartCoroutine(CloseRoutine());
    }

    IEnumerator OpenRoutine()
    {
        isAnimating = true;

        // 1. Fade the main panels out
        yield return Animate(mainGroup, mainGroup.transform, 1f, 0f, 1f, 1f, fadeOutTime);
        mainPanels.SetActive(false);

        // 2. Fade the app in while it grows a little
        ResetCameraView();
        appGroup.alpha = 0f;
        robotApp.transform.localScale = Vector3.one * startScale;
        robotApp.SetActive(true);
        yield return Animate(appGroup, robotApp.transform, 0f, 1f, startScale, 1f, fadeInTime);

        isAnimating = false;
    }

    IEnumerator CloseRoutine()
    {
        isAnimating = true;

        // 1. Fade the app out while it shrinks a little
        yield return Animate(appGroup, robotApp.transform, 1f, 0f, 1f, startScale, fadeOutTime);
        robotApp.SetActive(false);
        robotApp.transform.localScale = Vector3.one;

        // 2. Fade the main panels back in
        mainGroup.alpha = 0f;
        mainPanels.SetActive(true);
        yield return Animate(mainGroup, mainGroup.transform, 0f, 1f, 1f, 1f, fadeInTime);

        isAnimating = false;
    }

    // Fades a group and scales its object at the same time
    IEnumerator Animate(CanvasGroup group, Transform target,
                        float fromAlpha, float toAlpha,
                        float fromScale, float toScale, float time)
    {
        float timer = 0f;
        while (timer < time)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, timer / time);
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            target.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, t);
            yield return null;
        }
        group.alpha = toAlpha;
        target.localScale = Vector3.one * toScale;
    }

    void ResetCameraView()
    {
        cameraTitle.text = "[ CAMERA ]";
        cameraText.text = "SELECT A ROBOT FROM THE LIST";
    }

    void ShowCamera(int index)
    {
        cameraTitle.text = "[ CAMERA: " + robotNames[index] + " ]";
        cameraText.text = "NO SIGNAL\n\nCAMERA CURRENTLY OFFLINE\n\n" + robotNames[index] + " IS NOT CONNECTED";
    }
}