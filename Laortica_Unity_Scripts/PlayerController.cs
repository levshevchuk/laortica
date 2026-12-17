using UnityEngine;
using UnityEngine.Events;

public class PlayerController : MonoBehaviour
{
    [Header("Налаштування стіка джойстика")]
    [Range(0.05f, 0.5f)]
    public float stickDeadzone = 0.15f; // Захист, щоб стік не рухав героя сам по собі

    [Header("Додаткові дрібниці (не обов'язкові)")]
    public float actionCooldown = 0.2f; // Невелика пауза між діями
    public bool allowSprintToggle = false; // Якщо true — біг вмикається і вимикається натисканням

    [Header("Події для інших скриптів (фізика, дії)")]
    public UnityEvent<Vector2, bool> onMoveInput; // (напрямок X/Z, чи біжить)
    public UnityEvent onJumpPressed;
    public UnityEvent onEatOrDrinkPressed;
    public UnityEvent onEquipArmorPressed;
    public UnityEvent onPickUpPressed;
    public UnityEvent onAttackPressed;
    public UnityEvent onPausePressed;

    private bool isSprintToggled;
    private float nextActionTime;

    void Update()
    {
        ReadMovement();
        ReadJump();
        ReadActions();
    }

    void ReadMovement()
    {
        float moveX = 0f;
        float moveZ = 0f;

        // 1. Клавіатура ПК: ESDF
        if (Input.GetKey(KeyCode.E)) moveZ += 1f;
        if (Input.GetKey(KeyCode.D)) moveZ -= 1f;
        if (Input.GetKey(KeyCode.S)) moveX -= 1f;
        if (Input.GetKey(KeyCode.F)) moveX += 1f;

        // 2. Джойстик: лівий стік
        float stickX = Input.GetAxis("Horizontal");
        float stickZ = Input.GetAxis("Vertical");

        if (Mathf.Abs(stickX) < stickDeadzone) stickX = 0f;
        if (Mathf.Abs(stickZ) < stickDeadzone) stickZ = 0f;

        if (Mathf.Abs(stickX) > Mathf.Abs(moveX)) moveX = stickX;
        if (Mathf.Abs(stickZ) > Mathf.Abs(moveZ)) moveZ = stickZ;

        Vector2 moveDir = new Vector2(moveX, moveZ);
        if (moveDir.magnitude > 1f) moveDir.Normalize();

        // 3. Біг: Shift або кнопка джойстика
        bool holdRun = Input.GetKey(KeyCode.LeftShift) ||
                       Input.GetKey(KeyCode.RightShift) ||
                       Input.GetKey(KeyCode.JoystickButton8);

        if (allowSprintToggle)
        {
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.JoystickButton8))
            {
                isSprintToggled = !isSprintToggled;
            }
            if (moveDir.sqrMagnitude < 0.01f) isSprintToggled = false;
        }

        bool isRunning = allowSprintToggle ? isSprintToggled : holdRun;

        onMoveInput?.Invoke(moveDir, isRunning);
    }

    void ReadJump()
    {
        // Стрибок: V або кнопка джойстика
        if (Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.JoystickButton0))
        {
            onJumpPressed?.Invoke();
        }
    }

    void ReadActions()
    {
        if (Time.time < nextActionTime) return;

        bool triggered = false;

        // З'їсти / випити: C або кнопка джойстика
        if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton2))
        {
            onEatOrDrinkPressed?.Invoke();
            triggered = true;
        }
        // Одягнути обладунки: R або кнопка джойстика
        else if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton3))
        {
            onEquipArmorPressed?.Invoke();
            triggered = true;
        }
        // Підібрати: ЛКМ або кнопка джойстика
        else if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.JoystickButton5))
        {
            onPickUpPressed?.Invoke();
            triggered = true;
        }
        // Вдарити: ПКМ або кнопка джойстика
        else if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.JoystickButton1))
        {
            onAttackPressed?.Invoke();
            triggered = true;
        }
        // Додаткова деталь: пауза / меню на Esc або кнопку Start (Button7)
        else if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7))
        {
            onPausePressed?.Invoke();
            triggered = true;
        }

        if (triggered)
        {
            nextActionTime = Time.time + actionCooldown;
        }
    }
}
