#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace Fallaball.EditorTools
{
    /// <summary>Declares the notification job (Plugins/Android) and the sign-in return link in the generated Android manifest.</summary>
    public sealed class AndroidNotifyManifest : IPostGenerateGradleAndroidProject
    {
        private const string Android = "http://schemas.android.com/apk/res/android";
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(file);
            var manifest = doc.DocumentElement;
            foreach (var name in new[] { "android.permission.POST_NOTIFICATIONS", "android.permission.RECEIVE_BOOT_COMPLETED", "android.permission.ACCESS_NETWORK_STATE", "android.permission.INTERNET" })
                Add(doc, manifest, "uses-permission", name);
            var service = Add(doc, (XmlElement)manifest.SelectSingleNode("application"), "service", "com.fallaball.notify.NotifyJob");
            service.SetAttribute("permission", Android, "android.permission.BIND_JOB_SERVICE");
            service.SetAttribute("exported", Android, "false");
            AddSignInLink(doc, (XmlElement)manifest.SelectSingleNode("application"));
            doc.Save(file);
        }

        /// <summary>Lets the browser hand control back to the game after Google sign-in (fallaball://auth).</summary>
        private static void AddSignInLink(XmlDocument doc, XmlElement application)
        {
            foreach (XmlElement activity in application.SelectNodes("activity"))
            {
                if (activity.SelectSingleNode("intent-filter/action[@*[local-name()='name']='android.intent.action.MAIN']") == null) continue;
                if (activity.SelectSingleNode("intent-filter/data[@*[local-name()='scheme']='fallaball']") != null) return;
                var filter = doc.CreateElement("intent-filter");
                activity.AppendChild(filter);
                Add(doc, filter, "action", "android.intent.action.VIEW");
                Add(doc, filter, "category", "android.intent.category.DEFAULT");
                Add(doc, filter, "category", "android.intent.category.BROWSABLE");
                var data = doc.CreateElement("data");
                data.SetAttribute("scheme", Android, "fallaball");
                data.SetAttribute("host", Android, "auth");
                filter.AppendChild(data);
                return;
            }
        }

        private static XmlElement Add(XmlDocument doc, XmlElement parent, string tag, string name)
        {
            foreach (XmlNode n in parent.ChildNodes)
                if (n is XmlElement e && e.Name == tag && e.GetAttribute("name", Android) == name) return e;
            var element = doc.CreateElement(tag);
            element.SetAttribute("name", Android, name);
            parent.AppendChild(element);
            return element;
        }
    }
}
#endif
