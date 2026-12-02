using UnityEngine;

// Synchronizes the final boss Animator's phase booleans with its remaining health.
public class FinalBossPhases : MonoBehaviour
{
    [SerializeField] EnemyDefinition finalBoss;
    private float health;
    Animator animator;
    private bool battleHealthIsSet;
    
    void Start()
    {
        animator = GetComponent<Animator>();
        if (!battleHealthIsSet)
            health = finalBoss.getHP();
        FindPhase();
    }

    void Update()
    {
        if (!battleHealthIsSet)
            health = finalBoss.getHP();
        FindPhase();
    }

    public void SetBattleHealth(int currentHealth)
    {
        battleHealthIsSet = true;
        health = Mathf.Max(0, currentHealth);
        if (animator == null)
            animator = GetComponent<Animator>();
        FindPhase();
    }

    void FindPhase()
    {
        // Require the Animator before selecting one mutually exclusive phase state.
        if (animator == null)
            animator = GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogError("Final boss phase animation requires an Animator component.", this);
            enabled = false;
            return;
        }

        if (health >= 14000)
        {
            // First phase: full health above the 14,000 threshold.
            animator.SetBool("Phase1", true);
            animator.SetBool("Phase2", false);
            animator.SetBool("Phase3", false);
            animator.SetBool("Defeated", false);
        }
        else if (health >= 7000)
        {
            animator.SetBool("Phase1", false);
            animator.SetBool("Phase2", true);
            animator.SetBool("Phase3", false);
            animator.SetBool("Defeated", false);
        }
        else if (health > 0)
        {
            animator.SetBool("Phase1", false);
            animator.SetBool("Phase2", false);
            animator.SetBool("Phase3", true);
            animator.SetBool("Defeated", false);
        }
        else
        {
            animator.SetBool("Phase1", false);
            animator.SetBool("Phase2", false);
            animator.SetBool("Phase3", false);
            animator.SetBool("Defeated", true);
        }
    }

}
