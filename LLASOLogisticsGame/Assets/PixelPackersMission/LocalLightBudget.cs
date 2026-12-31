using System.Collections.Generic;
using LLASO.PlayMode;
using LLASO.Speed;
using UnityEngine;
namespace PixelPackersMission
{
 // Lamps that are far away are off, and only a few cast shadows. It also switches off what nobody can see (OldLeftovers).
 public sealed class LocalLightBudget : MonoBehaviour, IPlayModeLook
 {
  sealed class Entry { public Light light;public LightShadows shadows;public bool off,duplicate; }     // off: switched off here, not by another script
  readonly List<Entry> entries=new List<Entry>();
  readonly HashSet<Light> known=new HashSet<Light>();
  readonly List<Entry> shadowCandidates=new List<Entry>();
  Camera view;float nextUpdate,nextScan;int scans;
  public int activeLights,duplicateLights;
  void Awake(){OldLeftovers.SwitchOff(gameObject.scene);}
  void OnEnable(){nextScan=nextUpdate=0;scans=0;}
  // Only adds new lamps. It used to switch all of them on again every five seconds, which was a small hitch each time.
  void Scan()
  {
   if(entries.RemoveAll(e=>!e.light)>0)known.RemoveWhere(l=>!l);
   foreach(var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
   {
#if UNITY_EDITOR
    if(l.lightmapBakeType==LightmapBakeType.Baked)continue;     // only the editor knows this
#endif
    if(l.type==LightType.Directional||!l.enabled||!known.Add(l))continue;
    var e=new Entry{light=l,shadows=l.shadows};
    if(l.name=="Warehouse panel illumination")foreach(var other in entries)
     if(!other.duplicate&&other.light&&other.light.name==l.name&&(other.light.transform.position-l.transform.position).sqrMagnitude<.16f&&Vector3.Dot(other.light.transform.forward,l.transform.forward)>.98f){e.duplicate=true;duplicateLights++;break;}
    entries.Add(e);
   }
  }
  // None of our OnGUI scripts uses GUILayout. Without it Unity asks each of them once less in every frame.
  static void NoGuiLayout()
  {
   var ours=typeof(LocalLightBudget).Assembly;
   foreach(var m in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(m.GetType().Assembly==ours)m.useGUILayout=false;
  }
  void Update()
  {
   if(Time.unscaledTime>=nextScan){Scan();nextScan=Time.unscaledTime+5;if(++scans<=3)NoGuiLayout();}
   if(Time.unscaledTime<nextUpdate)return;nextUpdate=Time.unscaledTime+.2f;
   if(!view||!view.isActiveAndEnabled)view=Camera.main;if(!view)return;
   var p=view.transform.position;shadowCandidates.Clear();activeLights=0;
   foreach(var e in entries)
   {
    var l=e.light;if(!l)continue;float distance=(l.transform.position-p).sqrMagnitude,reach=l.range+22;
    if(e.duplicate||distance>=reach*reach){if(l.enabled){l.enabled=false;e.off=true;}continue;}
    if(e.off){l.enabled=true;e.off=false;}
    if(!l.enabled)continue;activeLights++;
    if(e.shadows!=LightShadows.None)shadowCandidates.Add(e);
   }
   shadowCandidates.Sort((a,b)=>(a.light.transform.position-p).sqrMagnitude.CompareTo((b.light.transform.position-p).sqrMagnitude));
   int faces=0;
   foreach(var e in shadowCandidates){int cost=e.light.type==LightType.Point?6:1;bool keep=faces+cost<=8;if(keep)faces+=cost;var want=keep?e.shadows:LightShadows.None;if(e.light.shadows!=want)e.light.shadows=want;}
  }
  void OnDisable()
  {
   foreach(var e in entries)if(e.light){if(e.off)e.light.enabled=true;e.light.shadows=e.shadows;}
   entries.Clear();known.Clear();duplicateLights=0;
  }
  // LLASO > Transform to Play Mode
  public void ShowInScene(PlayLook look){OldLeftovers.ShowInScene(gameObject.scene,look);}
 }
}
