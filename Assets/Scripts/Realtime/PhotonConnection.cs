using Photon.Pun;
using Photon.Realtime;
using System;
using UnityEngine;

public static class PhotonConnection
{
    [Serializable]
    private class ClientSettings
    {
        public string photonAppId = string.Empty;
    }

    public static bool Connect()
    {
        AppSettings settings = PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
        settings.AppIdRealtime = Environment.GetEnvironmentVariable("GWAK_PHOTON_APP_ID");
        if (string.IsNullOrWhiteSpace(settings.AppIdRealtime))
        {
            TextAsset config = Resources.Load<TextAsset>("GwakJaMyeong.local");
            if (config == null) return false;

            try
            {
                settings.AppIdRealtime = JsonUtility.FromJson<ClientSettings>(config.text)?.photonAppId;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        if (!Guid.TryParse(settings.AppIdRealtime, out _)) return false;

        settings.AppVersion = "swordcraft-2";
        return PhotonNetwork.ConnectUsingSettings(settings);
    }
}
