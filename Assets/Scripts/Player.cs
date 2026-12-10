using System;
using System.Collections.Generic;
using Google.MiniJSON;

[Serializable]
public class Player
{
    public string name;
    public int noteCount;
    public string profilePictureUrl;
    public Dictionary<string, bool> lidsTouched;

    public Player()
    {
        name = string.Empty;
        noteCount = 0;
        profilePictureUrl = string.Empty;
        lidsTouched = new Dictionary<string, bool>();
    }

    public Player(
        string name,
        int noteCount = 0,
        string profilePictureUrl = "",
        Dictionary<string, bool> lidsTouched = null)
    {
        this.name = name ?? string.Empty;
        this.noteCount = noteCount;
        this.profilePictureUrl = profilePictureUrl ?? string.Empty;
        this.lidsTouched = lidsTouched != null
            ? new Dictionary<string, bool>(lidsTouched)
            : new Dictionary<string, bool>();
    }

    /// <summary>
    /// Converts this player into a dictionary matching the v1template.json Users/{uid} schema.
    /// </summary>
    public Dictionary<string, object> ToDictionary()
    {
        var lids = new Dictionary<string, object>();
        if (lidsTouched != null)
        {
            foreach (KeyValuePair<string, bool> kvp in lidsTouched)
            {
                lids[kvp.Key] = kvp.Value;
            }
        }

        return new Dictionary<string, object>
        {
            { "name", name ?? string.Empty },
            { "noteCount", noteCount },
            { "profilePictureUrl", profilePictureUrl ?? string.Empty },
            { "lidsTouched", lids }
        };
    }

    /// <summary>
    /// Serializes this player to JSON, including the lidsTouched map
    /// (which Unity's JsonUtility cannot serialize).
    /// </summary>
    public string ToJson()
    {
        return Json.Serialize(ToDictionary());
    }

    /// <summary>
    /// Deserializes a JSON string matching the v1template.json Users/{uid} schema into a Player.
    /// </summary>
    public static Player FromJson(string json)
    {
        var player = new Player();
        if (string.IsNullOrWhiteSpace(json))
        {
            return player;
        }

        if (!(Json.Deserialize(json) is Dictionary<string, object> dict))
        {
            return player;
        }

        if (dict.TryGetValue("name", out object nameObj) && nameObj != null)
        {
            player.name = nameObj.ToString();
        }

        if (dict.TryGetValue("noteCount", out object countObj) && countObj != null)
        {
            player.noteCount = Convert.ToInt32(countObj);
        }

        if (dict.TryGetValue("profilePictureUrl", out object picObj) && picObj != null)
        {
            player.profilePictureUrl = picObj.ToString();
        }

        if (dict.TryGetValue("lidsTouched", out object lidsObj) &&
            lidsObj is Dictionary<string, object> lidsDict)
        {
            foreach (KeyValuePair<string, object> kvp in lidsDict)
            {
                if (kvp.Value != null)
                {
                    player.lidsTouched[kvp.Key] = Convert.ToBoolean(kvp.Value);
                }
            }
        }

        return player;
    }
}



