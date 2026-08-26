using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

[RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(NetworkAnimator))]
public class NetworkPlayer : NetworkBehaviour
{
    public NetworkVariable<int> Health = new(100);
    public NetworkVariable<int> Score = new(0);

    [SerializeField] private NetworkBullet bulletPrefab;

    private Animator animator;
    private TextMesh worldLabel;
    private Vector2 serverInput;
    private float nextAutoShotTime;
    private float nextServerShotTime;
    private const float MoveSpeed = 4f;

    public override void OnNetworkSpawn()
    {
        animator = GetComponent<Animator>();
        Health.OnValueChanged += OnHealthChanged;

        if (IsServer)
        {
            bool isHostPlayer = OwnerClientId == NetworkManager.ServerClientId;
            transform.position = isHostPlayer ? new Vector3(-4f, 0f, 0f) : new Vector3(4f, 0f, 0f);
            transform.rotation = Quaternion.LookRotation(isHostPlayer ? Vector3.right : Vector3.left);
        }

        if (IsOwner && Camera.main != null)
            Camera.main.GetComponent<FollowCamera>().Target = transform;

        SetCharacterColor();
        CreateWorldLabel();
    }

    public override void OnNetworkDespawn()
    {
        Health.OnValueChanged -= OnHealthChanged;
    }

    private void Update()
    {
        if (!IsOwner || !IsSpawned)
            return;

        Vector2 input = Vector2.zero;
        if (Health.Value > 0)
        {
            input.x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            input.y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);

            if (Input.GetKeyDown(KeyCode.Space))
                ShootServerRpc();
        }

        if (CommandLineMode.AutoPlay)
        {
            input = new Vector2(0f, Mathf.Sin(Time.time * 1.2f) * 0.35f);
            if (Time.time >= nextAutoShotTime)
            {
                nextAutoShotTime = Time.time + 0.55f;
                ShootServerRpc();
            }
        }

        SendInputServerRpc(input);
    }

    private void FixedUpdate()
    {
        if (!IsServer || Health.Value <= 0)
            return;

        Vector3 move = new Vector3(serverInput.x, 0f, serverInput.y);
        if (move.sqrMagnitude > 1f)
            move.Normalize();

        bool moving = move.sqrMagnitude > 0.001f;
        animator.SetBool("Moving", moving);

        if (!moving)
            return;

        transform.position += move * MoveSpeed * Time.fixedDeltaTime;
        transform.position = new Vector3(
            Mathf.Clamp(transform.position.x, -8.5f, 8.5f),
            0f,
            Mathf.Clamp(transform.position.z, -5f, 5f));
        if (CommandLineMode.AutoPlay)
        {
            bool isHostPlayer = OwnerClientId == NetworkManager.ServerClientId;
            transform.rotation = Quaternion.LookRotation(isHostPlayer ? Vector3.right : Vector3.left);
        }
        else
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 14f * Time.fixedDeltaTime);
        }
    }

    private void LateUpdate()
    {
        if (worldLabel == null || Camera.main == null)
            return;

        worldLabel.text = $"P{OwnerClientId + 1}  HP {Health.Value}  SCORE {Score.Value}";
        worldLabel.transform.rotation = Quaternion.LookRotation(worldLabel.transform.position - Camera.main.transform.position);
    }

    [ServerRpc]
    private void SendInputServerRpc(Vector2 input)
    {
        serverInput = input;
    }

    [ServerRpc]
    private void ShootServerRpc()
    {
        if (Health.Value <= 0 || Time.time < nextServerShotTime || bulletPrefab == null)
            return;

        nextServerShotTime = Time.time + 0.45f;
        Vector3 spawnPosition = transform.position + Vector3.up * 1.15f + transform.forward * 0.9f;
        NetworkBullet bullet = Instantiate(bulletPrefab, spawnPosition, transform.rotation);
        bullet.Initialize(OwnerClientId);
        bullet.NetworkObject.Spawn();
    }

    public void TakeDamage(int amount, ulong shooterClientId)
    {
        if (!IsServer || Health.Value <= 0)
            return;

        Health.Value = Mathf.Max(0, Health.Value - amount);
        Debug.Log($"NETWORK_HIT target=P{OwnerClientId + 1} health={Health.Value} shooter=P{shooterClientId + 1}");

        if (NetworkManager.ConnectedClients.TryGetValue(shooterClientId, out NetworkClient shooterClient) &&
            shooterClient.PlayerObject != null)
        {
            NetworkPlayer shooter = shooterClient.PlayerObject.GetComponent<NetworkPlayer>();
            if (shooter != null && shooter != this)
                shooter.Score.Value += 10;
        }

        if (Health.Value == 0)
        {
            serverInput = Vector2.zero;
            animator.SetBool("Moving", false);
            animator.SetBool("Dead", true);
            Debug.Log($"NETWORK_DEATH player=P{OwnerClientId + 1}");
        }
    }

    private void OnHealthChanged(int oldValue, int newValue)
    {
        if (newValue == 0 && animator != null)
            animator.SetBool("Dead", true);
    }

    private void SetCharacterColor()
    {
        Color color = OwnerClientId == NetworkManager.ServerClientId
            ? new Color(0.15f, 0.55f, 1f)
            : new Color(1f, 0.3f, 0.2f);

        foreach (Renderer rendererComponent in GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in rendererComponent.materials)
                material.color = color;
        }
    }

    private void CreateWorldLabel()
    {
        GameObject labelObject = new GameObject("Health And Score Label");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        worldLabel = labelObject.AddComponent<TextMesh>();
        worldLabel.anchor = TextAnchor.MiddleCenter;
        worldLabel.alignment = TextAlignment.Center;
        worldLabel.fontSize = 48;
        worldLabel.characterSize = 0.055f;
        worldLabel.color = Color.white;
        worldLabel.text = $"P{OwnerClientId + 1}  HP {Health.Value}  SCORE {Score.Value}";
        worldLabel.GetComponent<MeshRenderer>().sortingOrder = 20;
    }

    private void OnGUI()
    {
        if (!IsSpawned || Camera.main == null)
            return;

        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.25f);
        if (screen.z <= 0f)
            return;

        float x = screen.x - 55f;
        float y = Screen.height - screen.y;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, 114f, 18f), Texture2D.whiteTexture);
        GUI.color = new Color(0.15f, 0.15f, 0.15f);
        GUI.DrawTexture(new Rect(x, y, 110f, 14f), Texture2D.whiteTexture);
        GUI.color = Health.Value > 25 ? new Color(0.2f, 0.9f, 0.25f) : Color.red;
        GUI.DrawTexture(new Rect(x, y, 110f * Health.Value / 100f, 14f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x - 10f, y - 24f, 140f, 24f), $"P{OwnerClientId + 1}  HP {Health.Value}  Score {Score.Value}");

        if (IsOwner)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(20f, Screen.height - 65f, 460f, 40f), $"YOUR HEALTH: {Health.Value}    SCORE: {Score.Value}", style);
        }
    }
}
