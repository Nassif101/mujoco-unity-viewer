using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The site the scene's art represents: the checksum a session's Hello gives for the same site, and the art.</summary>
    public sealed class ViewerSite : MonoBehaviour
    {
        [SerializeField] private string checksum = "";
        [SerializeField] private GameObject art;

        public string Checksum => checksum;
        public GameObject Art => art;

        /// <summary>Shows the art for a session on the site it represents, and hides it for any other: then it returns a notice
        /// that says so, else null.</summary>
        public string Show(string sessionChecksum, string siteName)
        {
            var own = sessionChecksum == checksum;
            art.SetActive(own);
            return own ? null : $"no art for the site {siteName}: drawn as boxes";
        }

        public void Configure(string siteChecksum, GameObject siteArt)
        {
            checksum = siteChecksum;
            art = siteArt;
        }
    }
}
