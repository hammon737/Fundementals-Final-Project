using UnityEngine;

public class FinalBossPhases : MonoBehaviour
{
    Animator animator;
    BattleSystem battlesystem;
    int healith;
    
    void Start()
    {
        animator = GetComponent<Animator>();
        battlesystem = GetComponent<battlesystem>();
        health = battlesystem.EnemyState.HP;
    }

    void Update()
    {
        health = battlesystem.EnemyState.HP;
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
