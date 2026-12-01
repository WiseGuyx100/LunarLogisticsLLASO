using System.Collections;
using TMPro;
using UnityEngine;

public class ComputerScreen : MonoBehaviour
{
    public GameObject computerUI;           // the ComputerUI panel
    public CanvasGroup computerCanvasGroup; // the Canvas Group on ComputerUI
    public TMP_Text terminalText;           // the TerminalText object
    public Transform cameraSpot;            // the CameraSpot object
    public MonoBehaviour playerController;  // your player movement script
    public MonoBehaviour[] otherScriptsToDisable; // mouse look, pickup, etc.

    public float interactDistance = 3f;
    public float typeSpeed = 0.02f;
    public float moveTime = 1.2f;   // how long the camera glide takes
    public float fadeTime = 0.8f;   // how long the screen fade takes

    bool isOn = false;
    bool isBusy = false;
    Vector3 oldCamPos;
    Quaternion oldCamRot;
    Coroutine bootRoutine;

    string[] bootLines =
    {
        "RETRO-OS BOOT LOADER v1.0",
        "",
        "CHECKING MEMORY...... 64K OK",
        "LOADING SYSTEM FILES...",
        "STARTING DISPLAY....... OK",
        "",
        "WELCOME, USER.",
        ""
    };

    void Start()
    {
        computerCanvasGroup.alpha = 0f;
        computerUI.SetActive(false);
    }

    void Update()
    {
        if (isBusy) return;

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

        // 1. Glide the camera to the screen
        yield return MoveCamera(cam, cameraSpot.position, cameraSpot.rotation);

        // 2. Fade the green screen in
        computerCanvasGroup.alpha = 0f;
        computerUI.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return FadeScreen(0f, 1f);

        // 3. Start typing the boot text
        isBusy = false;
        bootRoutine = StartCoroutine(BootSequence());
    }

    IEnumerator TurnOffRoutine()
    {
        isBusy = true;
        if (bootRoutine != null) StopCoroutine(bootRoutine);

        // 1. Fade the screen out
        yield return FadeScreen(1f, 0f);
        computerUI.SetActive(false);

        // 2. Glide the camera back
        Transform cam = Camera.main.transform;
        yield return MoveCamera(cam, oldCamPos, oldCamRot);

        // 3. Give the player control back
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

    IEnumerator FadeScreen(float from, float to)
    {
        float timer = 0f;
        while (timer < fadeTime)
        {
            timer += Time.deltaTime;
            computerCanvasGroup.alpha = Mathf.Lerp(from, to, timer / fadeTime);
            yield return null;
        }
        computerCanvasGroup.alpha = to;
    }

    IEnumerator BootSequence()
    {
        terminalText.text = "";

        foreach (string line in bootLines)
        {
            foreach (char c in line)
            {
                terminalText.text += c;
                yield return new WaitForSeconds(typeSpeed);
            }
            terminalText.text += "\n";
            yield return new WaitForSeconds(0.3f);
        }

        // Blinking cursor until you press Esc
        string baseText = terminalText.text;
        while (true)
        {
            terminalText.text = baseText + "> _";
            yield return new WaitForSeconds(0.5f);
            terminalText.text = baseText + ">  ";
            yield return new WaitForSeconds(0.5f);
        }
    }
}