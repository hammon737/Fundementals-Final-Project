using UnityEngine;

public class FinalBossPhases : MonoBehaviour
{
    [SerializeField] EnemyDefinition finalBoss;
    private float health;
    Animator animator;
    
    void Start()
    {
        animator = GetComponent<Animator>();
        health = finalBoss.getHP();
    }

    void Update()
    {
        health = finalBoss.getHP();
        FindPhase();
    }

    void FindPhase()
    {
        if (health >= 14000)
        {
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
        else if (health == 0)
        {
            animator.SetBool("Phase1", false);
            animator.SetBool("Phase2", false);
            animator.SetBool("Phase3", false);
            animator.SetBool("Defeated", true);
        }
    }

}
