#if UNITY_6000_7_OR_NEWER
using ObjectId = UnityEngine.EntityId;
#else
using ObjectId = System.Int32;
#endif
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MacacaGames.ViewSystem;
public class ViewStateBehaviour : StateMachineBehaviour
{
    static Dictionary<ObjectId, ViewElement> veDict = new Dictionary<ObjectId, ViewElement>();
    override public void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if(animator.IsInTransition(0) || !stateInfo.IsName("Disable"))
            return;

        ViewElement viewElement;
        if (!veDict.TryGetValue(ViewSystemUtilitys.GetObjectId(animator.gameObject), out viewElement))
        {
            viewElement = animator.GetComponentInParent<ViewElement>();
            veDict.Add(ViewSystemUtilitys.GetObjectId(animator.gameObject),viewElement);
        }

        //viewElement.OnLeaveAnimationFinish();
    }
    // override public void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    // {
    // }
    // override public void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    // {
    // }
    // override public void OnStateMove(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    // {
    // }
    // override public void OnStateIK(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    // {
    // }
}
