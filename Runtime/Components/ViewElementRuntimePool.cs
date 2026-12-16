#if UNITY_6000_7_OR_NEWER
using ObjectId = UnityEngine.EntityId;
#else
using ObjectId = System.Int32;
#endif
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace MacacaGames.ViewSystem
{
    public class ViewElementRuntimePool : MonoBehaviour
    {
        ViewElementPool _hierachyPool;
        public void Init(ViewElementPool hierachyPool)
        {
            _hierachyPool = hierachyPool;
        }
        [System.NonSerialized]
        Dictionary<ObjectId, Queue<ViewElement>> veDicts = new Dictionary<ObjectId, Queue<ViewElement>>();

#if UNITY_EDITOR
        public Dictionary<ObjectId, Queue<ViewElement>> GetDicts()
        {
            return veDicts;
        }
        public Dictionary<ObjectId, string> veNameDicts = new Dictionary<ObjectId, string>();
        public Queue<ViewElement> GetRecycleQueue()
        {
            return recycleQueue;
        }
#endif
        [System.NonSerialized]
        Dictionary<ObjectId, ViewElement> uniqueVeDicts = new Dictionary<ObjectId, ViewElement>();
        Queue<ViewElement> recycleQueue = new Queue<ViewElement>();
        public void QueueViewElementToRecovery(ViewElement toRecovery)
        {


            toRecovery.rectTransform.SetParent(_hierachyPool.transformCache, true);

            if (toRecovery.IsUnique)
            {
                // unique ViewElement just needs to disable gameObject
                RecoveryViewElement(toRecovery);
            }
            else
            {
                if (!recycleQueue.Contains(toRecovery))
                    recycleQueue.Enqueue(toRecovery);
            }
        }
        public void RecoveryViewElement(ViewElement toRecovery)
        {
            // Debug.Log($"Recovery {toRecovery.name}");
            if (toRecovery.IsUnique)
            {
                // unique ViewElement just needs to disable gameObject
                toRecovery.gameObject.SetActive(false);
            }
            else
            {
                if (!veDicts.TryGetValue(toRecovery.PoolKey, out Queue<ViewElement> veQueue))
                {
                    ViewSystemLog.LogWarning("Cannot find pool of ViewElement " + toRecovery.name + ", Destroy directly.", toRecovery);
                    DestroyViewElementHierarchy(toRecovery);
                    return;
                }

                int nestedUniqueCount = toRecovery
                    .GetComponentsInChildren<ViewElement>(true)
                    .Count(x => x != toRecovery && x.IsUnique);
                bool ignoreRecoveryPolicy = toRecovery.IgnoreRecoveryPolicyOnce;
                toRecovery.IgnoreRecoveryPolicyOnce = false;
                bool destroyRequested = !ignoreRecoveryPolicy &&
                                        (toRecovery.recoveryPolicy == ViewElementRecoveryPolicy.DestroyOnRecovery ||
                                         (toRecovery.recoveryPolicy == ViewElementRecoveryPolicy.KeepN &&
                                          veQueue.Count >= Mathf.Max(0, toRecovery.recoveryKeepCount)));

                if (destroyRequested && nestedUniqueCount > 0)
                {
                    ViewSystemLog.LogWarning(
                        $"Skip destroying ViewElement {toRecovery.name}: hierarchy contains {nestedUniqueCount} nested unique ViewElement(s).",
                        toRecovery);
                    destroyRequested = false;
                }

                if (destroyRequested)
                {
                    toRecovery.gameObject.SetActive(false);
                    DestroyViewElementHierarchy(toRecovery);
                    return;
                }

                toRecovery.gameObject.SetActive(false);
                veQueue.Enqueue(toRecovery);
            }
        }

        internal static void DestroyViewElementHierarchy(ViewElement viewElement)
        {
            if (viewElement == null)
            {
                return;
            }

            viewElement.PrepareForPermanentDestroy();
            UnityEngine.Object.Destroy(viewElement.gameObject);
        }
        const int maxRecoveryPerFrame = 5;
        public Coroutine RecoveryQueuedViewElement(bool force = false)
        {
            return StartCoroutine(RecoveryQueuedViewElementRunner(force));
        }

        IEnumerator RecoveryQueuedViewElementRunner(bool force)
        {
            int max = force ? recycleQueue.Count : maxRecoveryPerFrame;
            while (recycleQueue.Count > 0)
            {
                for (int i = 0; i < max; i++)
                {
                    if (recycleQueue.Count > 0)
                    {
                        var a = recycleQueue.Dequeue();
                        RecoveryViewElement(a);
                    }
                }
                yield return null;
            }
        }
        public ViewElement PrewarmUniqueViewElement(ViewElement source)
        {
            if (!source.IsUnique)
            {
                ViewSystemLog.LogWarning("The ViewElement trying to Prewarm is not an unique ViewElement");
                return null;
            }
            var key = ViewSystemUtilitys.GetObjectId(source);
            if (!uniqueVeDicts.ContainsKey(key))
            {

                var temp = UnityEngine.Object.Instantiate(source, _hierachyPool.rectTransform);
                temp.name = source.name;
                uniqueVeDicts.Add(key, temp);
                temp.gameObject.SetActive(false);
                return temp;
            }
            else
            {
                ViewSystemLog.LogWarning("ViewElement " + source.name + " has been prewarmed");
                return uniqueVeDicts[key];
            }
        }
        public ViewElement RequestViewElement(ViewElement source)
        {
            ViewElement result;
            var key = ViewSystemUtilitys.GetObjectId(source);

            if (source.IsUnique)
            {
                if (!uniqueVeDicts.TryGetValue(key, out result))
                {
                    result = UnityEngine.Object.Instantiate(source, _hierachyPool.rectTransform);
                    result.gameObject.SetActive(false);
                    result.name = source.name;
                    uniqueVeDicts.Add(key, result);
                }
            }
            else
            {
                Queue<ViewElement> veQueue;
                if (!veDicts.TryGetValue(key, out veQueue))
                {
                    veQueue = new Queue<ViewElement>();
                    veDicts.Add(key, veQueue);
#if UNITY_EDITOR
                    veNameDicts.Add(key, source.name);
#endif
                }
                if (veQueue.Count > 0)
                {
                    result = veQueue.Dequeue();
                    // Debug.Log($"Request {source.name} from dequeue :  { Time.frameCount}");
                }
                else
                {
                    var a = UnityEngine.Object.Instantiate(source, _hierachyPool.rectTransform);
                    a.gameObject.SetActive(false);
                    a.name = source.name;
                    result = a;
                    // Debug.Log($"Request {source.name} from generate new one : { Time.frameCount}");
                }
            }
            result.PoolKey = key;
            return result;
        }
    }
}
