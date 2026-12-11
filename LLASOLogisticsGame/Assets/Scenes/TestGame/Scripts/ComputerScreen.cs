using System;
using System.Collections;
using TMPro;
using UnityEngine;

public class ComputerScreen : MonoBehaviour
{
    [Header("Whole computer UI")]
    public GameObject computerUI;
    public CanvasGroup computerCanvasGroup;

    [Header("Boot screen")]
    public GameObject bootScreen;
    public CanvasGroup bootGroup;
    public TMP_Text terminalText;

    [Header("Desktop")]
    public GameObject desktop;
    public CanvasGroup desktopGroup;

    [Header("Camera and player")]
    public Transform cameraSpot;
    public MonoBehaviour playerController;
    public MonoBehaviour[] otherScriptsToDisable;

    [Header("Login")]
    public string correctUser = "admin";
    public string correctPassword = "pixlepackers";
    public int maxInputLength = 20;

    [Header("Settings")]
    public float interactDistance = 3f;
    public float typeSpeed = 0.02f;
    public float moveTime = 1.2f;
    public float fadeTime = 0.8f;
    public float bootToDesktopFade = 0.6f;

    bool isOn = false;
    bool isBusy = false;

    public bool inputLocked = false;
    Vector3 oldCamPos;
    Quaternion oldCamRot;
    Coroutine bootRoutine;
    string lastInput = "";

    string[] bootLines =
    {
        "RETRO-OS BOOT LOADER v1.0",
        "",
        "CHECKING MEMORY...... 64K OK",
        "LOADING SYSTEM FILES...",
        "STARTING DISPLAY....... OK",
        "",
        "LOGIN REQUIRED",
        ""
    };

    void Start()
    {
        computerCanvasGroup.alpha = 0f;
        computerUI.SetActive(false);
    }

    void Update()
    {
        if (isBusy || inputLocked) return;

        if (!isOn)
        {
            if (Input.GetKeyDown(KeyCode.E) && LookingAtComputer())
            {
                StartCoroutine(TurnOnRoutine());
            }
        }
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            StartCoroutine(TurnOffRoutine());
        }
    }

    bool LookingAtComputer()
    {
        Transform cam = Camera.main.transform;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, interactDistance))
        {
            return hit.transform == transform || hit.transform.IsChildOf(transform);
        }
        return false;
    }

    void SetPlayerControl(bool on)
    {
        if (playerController != null) playerController.enabled = on;
        foreach (MonoBehaviour script in otherScriptsToDisable)
        {
            if (script != null) script.enabled = on;
        }
    }

    IEnumerator TurnOnRoutine()
    {
        isBusy = true;
        isOn = true;
        SetPlayerControl(false);

        Transform cam = Camera.main.transform;
        oldCamPos = cam.position;
        oldCamRot = cam.rotation;

        yield return MoveCamera(cam, cameraSpot.position, cameraSpot.rotation);

        bootScreen.SetActive(true);
        bootGroup.alpha = 1f;
        desktop.SetActive(false);
        desktopGroup.alpha = 0f;
        terminalText.text = "";

        computerCanvasGroup.alpha = 0f;
        computerUI.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return FadeGroup(computerCanvasGroup, 0f, 1f, fadeTime);

        isBusy = false;
        bootRoutine = StartCoroutine(BootSequence());
    }

    IEnumerator TurnOffRoutine()
    {
        isBusy = true;
        if (bootRoutine != null) StopCoroutine(bootRoutine);

        yield return FadeGroup(computerCanvasGroup, 1f, 0f, fadeTime);
        computerUI.SetActive(false);

        Transform cam = Camera.main.transform;
        yield return MoveCamera(cam, oldCamPos, oldCamRot);

        SetPlayerControl(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        isOn = false;
        isBusy = false;
    }

    IEnumerator MoveCamera(Transform cam, Vector3 targetPos, Quaternion targetRot)
    {
        Vector3 startPos = cam.position;
        Quaternion startRot = cam.rotation;
        float timer = 0f;

        while (timer < moveTime)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, timer / moveTime);
            cam.position = Vector3.Lerp(startPos, targetPos, t);
            cam.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        cam.position = targetPos;
        cam.rotation = targetRot;
    }

    IEnumerator FadeGroup(CanvasGroup group, float from, float to, float time)
    {
        float timer = 0f;
        while (timer < time)
        {
            timer += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, timer / time);
            yield return null;
        }
        group.alpha = to;
    }

    // Types one line onto the screen letter by letter
    IEnumerator TypeLine(string line)
    {
        foreach (char c in line)
        {
            terminalText.text += c;
            yield return new WaitForSeconds(typeSpeed);
        }
        terminalText.text += "\n";
    }

    // Lets the player type a line. The result goes into "lastInput".
    IEnumerator ReadLine(string prompt, bool masked)
    {
        string baseText = terminalText.text;
        string typed = "";

        yield return null; // skip any key left over from the last frame

        while (true)
        {
            foreach (char c in Input.inputString)
            {
                if (c == '\n' || c == '\r')
                {
                    string finalShown = masked ? new string('*', typed.Length) : typed;
                    terminalText.text = baseText + prompt + finalShown + "\n";
                    lastInput = typed;
                    yield break;
                }
                else if (c == '\b')
                {
                    if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
                }
                else if (!char.IsControl(c) && typed.Length < maxInputLength)
                {
                    typed += c;
                }
            }

            string shown = masked ? new string('*', typed.Length) : typed;
            bool cursorOn = Mathf.FloorToInt(Time.time * 2f) % 2 == 0;
            terminalText.text = baseText + prompt + shown + (cursorOn ? "_" : " ");

            yield return null;
        }
    }

    IEnumerator BootSequence()
    {
        terminalText.text = "";

        // 1. Boot text
        foreach (string line in bootLines)
        {
            yield return TypeLine(line);
            yield return new WaitForSeconds(0.3f);
        }

        string bootText = terminalText.text;

        // 2. Login (repeats until correct)
        while (true)
        {
            terminalText.text = bootText;

            yield return ReadLine("USER: ", false);
            string user = lastInput;

            yield return ReadLine("PASSWORD: ", true);
            string pass = lastInput;

            bool userOk = string.Equals(user, correctUser, StringComparison.OrdinalIgnoreCase);
            bool passOk = pass == correctPassword;

            if (userOk && passOk) break;

            yield return TypeLine("");
            yield return TypeLine("ACCESS DENIED");
            yield return new WaitForSeconds(1.2f);
        }

        // 3. Access granted
        yield return TypeLine("");
        yield return TypeLine("ACCESS GRANTED");
        yield return TypeLine("WELCOME, " + correctUser.ToUpper() + ".");
        yield return new WaitForSeconds(1.2f);

        // 4. Fade boot text out, desktop in
        yield return FadeGroup(bootGroup, 1f, 0f, bootToDesktopFade);
        bootScreen.SetActive(false);

        desktopGroup.alpha = 0f;
        desktop.SetActive(true);
        yield return FadeGroup(desktopGroup, 0f, 1f, bootToDesktopFade);
    }
}