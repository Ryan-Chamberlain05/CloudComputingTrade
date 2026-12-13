using UnityEngine;
using Unity.Netcode;

public class SwordTrade : NetworkBehaviour
{
    public string[] swordNames = { "Iron Sword", "Fire Sword", "Ice Sword" };

    public NetworkVariable<int> sword = new NetworkVariable<int>();

    const ulong None = ulong.MaxValue;
    ulong pendingFromServer = None; 
    ulong incomingFromClient = None; 
    string message = "";

    public override void OnNetworkSpawn()
    {
        if (IsServer)
            sword.Value = (int)(OwnerClientId % (ulong)swordNames.Length);
    }

    string SwordName() => swordNames[Mathf.Clamp(sword.Value, 0, swordNames.Length - 1)];

    [ServerRpc]
    void RequestServerRpc(ulong targetId)
    {
        var target = GetPlayer(targetId);
        if (target == null || target == this) return;

        target.pendingFromServer = OwnerClientId;
        target.ShowRequestClientRpc(OwnerClientId, To(targetId));
    }

    [ServerRpc]
    void AcceptServerRpc()
    {
        var other = GetPlayer(pendingFromServer);
        pendingFromServer = None;
        if (other == null) return;

        int tmp = sword.Value;
        sword.Value = other.sword.Value;
        other.sword.Value = tmp;

        MessageClientRpc("Trade complete!", To(OwnerClientId));
        other.MessageClientRpc("Trade complete!", To(other.OwnerClientId));
    }

    [ServerRpc]
    void DeclineServerRpc()
    {
        var other = GetPlayer(pendingFromServer);
        pendingFromServer = None;
        if (other != null)
            other.MessageClientRpc("Trade declined.", To(other.OwnerClientId));
    }

    SwordTrade GetPlayer(ulong clientId)
    {
        if (NetworkManager.ConnectedClients.TryGetValue(clientId, out var c) && c.PlayerObject != null)
            return c.PlayerObject.GetComponent<SwordTrade>();
        return null;
    }

    static ClientRpcParams To(ulong clientId) => new ClientRpcParams
    {
        Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
    };

    [ClientRpc]
    void ShowRequestClientRpc(ulong fromClient, ClientRpcParams p = default)
    {
        incomingFromClient = fromClient;
    }

    [ClientRpc]
    void MessageClientRpc(string msg, ClientRpcParams p = default)
    {
        message = msg;
    }

    void OnGUI()
    {
        if (!IsOwner) return;

        GUILayout.BeginArea(new Rect(Screen.width - 260, 10, 250, 300), GUI.skin.box);
        GUILayout.Label($"You are player {OwnerClientId}");
        GUILayout.Label($"Your sword: {SwordName()}");
        if (message != "") GUILayout.Label(message);

        if (incomingFromClient != None)
        {
            GUILayout.Label($"Player {incomingFromClient} wants to swap swords");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Accept")) { AcceptServerRpc(); incomingFromClient = None; }
            if (GUILayout.Button("Decline")) { DeclineServerRpc(); incomingFromClient = None; }
            GUILayout.EndHorizontal();
        }

        foreach (var other in FindObjectsByType<SwordTrade>(FindObjectsSortMode.None))
        {
            if (other.IsOwner) continue;
            if (GUILayout.Button($"Swap with player {other.OwnerClientId} ({other.SwordName()})"))
            {
                message = "Request sent...";
                RequestServerRpc(other.OwnerClientId);
            }
        }

        GUILayout.EndArea();
    }
}
