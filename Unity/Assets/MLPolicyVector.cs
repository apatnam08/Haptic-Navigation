using UnityEngine;
using System;
using System.Linq;

public class MLPolicyVector : MonoBehaviour
{
    [Serializable]
    public class PolicyData
    {
        public int[] policy_vector;
        public int total_states;
        public int max_state_index;
        public int action_space_size;
    }

    public static MLPolicyVector Instance;

    [Header("Policy Configuration")]
    public TextAsset policyJsonFile;  

    public PolicyData data;
    public (int a0, int a1, int a2, int a3)[] ALL_ACTIONS;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        LoadPolicy();
    }

    private void LoadPolicy()
    {
        if (policyJsonFile == null)
        {
            Debug.LogError("No policy JSON file assigned to MLPolicyManager");
            return;
        }

        data = JsonUtility.FromJson<PolicyData>(policyJsonFile.text);
        Debug.Log($"Loaded policy: {data.total_states} states, {data.action_space_size} actions.");

        // Build the 4-actuator combinations: (0-3)^4 = 256 total
        int[] levels = { 0, 1, 2, 3 };
        ALL_ACTIONS = (
            from a0 in levels
            from a1 in levels
            from a2 in levels
            from a3 in levels
            select (a0, a1, a2, a3)
        ).ToArray();
    }

    public (int, int, int, int) GetActionForState(int state)
    {
        if (data == null || data.policy_vector == null) return (0, 0, 0, 0);
        if (state < 0 || state >= data.policy_vector.Length) return (0, 0, 0, 0);

        int actionIndex = data.policy_vector[state];
        if (actionIndex < 0 || actionIndex >= ALL_ACTIONS.Length) return (0, 0, 0, 0);

        return ALL_ACTIONS[actionIndex];
    }
}
