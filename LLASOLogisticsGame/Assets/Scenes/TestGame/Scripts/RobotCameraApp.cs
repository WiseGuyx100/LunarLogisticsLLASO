using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RobotCameraApp : MonoBehaviour
{
    [Header("Computer")]
    public ComputerScreen computerScreen;   // the ComputerScreen block

    [Header("Desktop pieces")]
    public GameObject mainPanels;   // the Main object
    public GameObject robotApp;     // the RobotApp object
    public Button openButton;       // Button1
    public Button backButton;       // BackButton

    [Header("Fade groups")]
    public CanvasGroup mainGroup;   // Canvas Group on Main
    public CanvasGroup appGroup;    // Canvas Group on RobotApp

    [Header("Robots (same order everywhere)")]
    public string[] robotNames = { "CHARLIE", "DELTA", "ECHO", "FOXTROT", "HOTEL" };
    public Button[] robotButtons;
    [Tooltip("Drag each robot from the Hierarchy. Leave a slot empty for robots that are not set up yet.")]
    public GameObject[] robotObjects;

    [Header("Camera view")]
    public TMP_Text cameraTitle;
    public TMP_Text cameraText;

    [Header("Animation")]
    public float fadeOutTime = 0.2f;
    public float fadeInTime = 0.3f;
    [Range(0.5f, 1f)] public float startScale = 0.95f;
    public float connectTime = 1.5f;

    bool isAnimating = false;
    bool isConnecting = false;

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
        isConnecting = false;

        if (computerScreen != null) computerScreen.inputLocked = false;

        robotApp.SetActive(false);
        appGroup.alpha = 1f;
        robotApp.transform.localScale = Vector3.one;

        mainPanels.SetActive(true);
        mainGroup.alpha = 1f;
    }

    void OpenApp()
    {
        if (isAnimating || isConnecting) return;
        StartCoroutine(OpenRoutine());
    }

    void CloseApp()
    {
        if (isAnimating || isConnecting) return;
        StartCoroutine(CloseRoutine());
    }

    IEnumerator OpenRoutine()
    {
        isAnimating = true;

        yield return Animate(mainGroup, mainGroup.transform, 1f, 0f, 1f, 1f, fadeOutTime);
        mainPanels.SetActive(false);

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

        yield return Animate(appGroup, robotApp.transform, 1f, 0f, 1f, startScale, fadeOutTime);
        robotApp.SetActive(false);
        robotApp.transform.localScale = Vector3.one;

        mainGroup.alpha = 0f;
        mainPanels.SetActive(true);
        yield return Animate(mainGroup, mainGroup.transform, 0f, 1f, 1f, 1f, fadeInTime);

        isAnimating = false;
    }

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

    // Finds the robot control script on the object in this slot (or null if there is none)
    IComputerLinkRobot GetRobot(int index)
    {
        if (robotObjects == null || index >= robotObjects.Length) return null;
        if (robotObjects[index] == null) return null;

        IComputerLinkRobot robot = robotObjects[index].GetComponent<IComputerLinkRobot>();
        if (robot == null)
        {
            Debug.LogWarning("RobotCameraApp: '" + robotObjects[index].name +
                             "' has no robot control script with the computer link. Check that its script has IComputerLinkRobot added.");
        }
        return robot;
    }

    void ShowCamera(int index)
    {
        if (isAnimating || isConnecting) return;

        IComputerLinkRobot robot = GetRobot(index);

        if (robot != null)
        {
            StartCoroutine(ConnectRoutine(index, robot));
        }
        else
        {
            cameraTitle.text = "[ CAMERA: " + robotNames[index] + " ]";
            cameraText.text = "NO SIGNAL\n\nCAMERA CURRENTLY OFFLINE\n\n" + robotNames[index] + " IS NOT CONNECTED";
        }
    }

    IEnumerator ConnectRoutine(int index, IComputerLinkRobot robot)
    {
        isConnecting = true;
        computerScreen.inputLocked = true;   // Esc is ignored from here on

        GameObject robotObject = robotObjects[index];
        string robotName = robotNames[index];
        cameraTitle.text = "[ CAMERA: " + robotName + " ]";

        // 1. "Connecting..." with moving dots
        float timer = 0f;
        while (timer < connectTime)
        {
            timer += Time.deltaTime;
            int dots = Mathf.FloorToInt(timer * 3f) % 4;
            cameraText.text = "ESTABLISHING LINK TO " + robotName + new string('.', dots);
            yield return null;
        }
        cameraText.text = "LINK ESTABLISHED";
        yield return new WaitForSeconds(0.4f);

        // 2. Hide the computer and hand control to the robot
        computerScreen.computerCanvasGroup.alpha = 0f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        robot.TakeControl();

        // 3. Wait until the player presses 0 to leave the robot
        yield return null;
        while (robotObject != null && robot.IsControlled)
        {
            yield return null;
        }

        // 4. Back at the computer
        computerScreen.computerCanvasGroup.alpha = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        computerScreen.inputLocked = false;

        cameraTitle.text = "[ CAMERA ]";
        cameraText.text = "LINK CLOSED\n\nSELECT A ROBOT FROM THE LIST";
        isConnecting = false;
    }
}