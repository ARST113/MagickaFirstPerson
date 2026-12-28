using System.Collections.Generic;
using System.IO;
using System;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Magicka.GameLogic.GameStates;
using Magicka.GameLogic.Entities;
using Magicka.Graphics;
using MagickaFirstPerson;
using JigLibX.Collision;
using JigLibX.Geometry;
using JigLibX.Physics;

internal static class SpeakerTest
{
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static Type hooks = typeof(RuntimeHooks);
    static MethodInfo frame = hooks.GetMethod("FrameCutscene", Flags);
    static object Raw(Type t) {
        object item=FormatterServices.GetUninitializedObject(t);
        GC.SuppressFinalize(item);
        return item;
    }
    static FieldInfo Find(Type type,string field) {
        while(type!=null) {
            FieldInfo info=type.GetField(field, Flags);
            if(info!=null) return info;
            type=type.BaseType;
        }
        throw new Exception(field);
    }
    static void Set(object obj,string field,object value) {
        Find(obj.GetType(),field).SetValue(obj,value);
    }
    static object Child(object parent, string field) {
        object child=Raw(Find(parent.GetType(),field).FieldType);
        Set(parent,field,child);
        return child;
    }
    static void Check(bool test, string msg) {
        if(!test) throw new Exception(msg);
    }
    static object state,camera,scene,boss;
    static Body body;
    static void SetStatic(Type t, string name,object value){Find(t,name).SetValue(null,value);}
    static object Trigger(int key,bool fired) {
        object item=Raw(typeof(Magicka.Levels.Triggers.Trigger));
        Set(item,"mHasTriggered",fired);
        ((Magicka.Levels.GameScene)scene).Triggers.Add(key,(Magicka.Levels.Triggers.Trigger)item);
        return item;
    }
