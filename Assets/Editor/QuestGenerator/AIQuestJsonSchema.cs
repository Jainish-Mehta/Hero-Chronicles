using System;
using System.Collections.Generic;

[Serializable]
public class AIQuestPackage
{
    public AIQuestData quest = new AIQuestData();
    public AINpcData npc = new AINpcData();
    public List<AIDialogueNodeData> dialogueNodes = new List<AIDialogueNodeData>();
}

[Serializable]
public class AIQuestData
{
    public string questId;
    public string questName;
    public int questLevel = 1;
    public string description;

    // Optional Kill Objective
    public string targetMonsterId;
    public int requiredAmount;

    // Rewards
    public int expReward = 25;
    public List<AIRewardItemData> rewardItems = new List<AIRewardItemData>();

    // Optional Item / Actor / Location Objectives
    public List<AIOtherObjectiveData> objectives = new List<AIOtherObjectiveData>();
}

[Serializable]
public class AIRewardItemData
{
    public string itemName;
    public int amount = 1;
}

[Serializable]
public class AIOtherObjectiveData
{
    public string type; // "Item", "Actor", or "Location"
    public string targetName;
    public string description;
    public int requiredAmount = 1;
}

[Serializable]
public class AINpcData
{
    public string mode = "spawnNew"; // "spawnNew" or "attachExisting"
    public string existingNpcName;
    public string name;
    public string pawnColor = "Blue"; // "Blue", "Red", "Purple", "Yellow"
    public string defaultState = "Idle"; // "Idle" or "Wanderer"
    public string spawnZone = "Island_1";
    public bool useCoordinates;
    public float spawnX;
    public float spawnY;
}

[Serializable]
public class AIDialogueNodeData
{
    public string id;
    public string role; // "Offer", "OfferAccept", "OfferDecline", "Branch", "InProgress", "TurnIn", "PostComplete"
    public List<AIDialogueLineData> lines = new List<AIDialogueLineData>();
    public List<AIDialogueOptionData> options = new List<AIDialogueOptionData>();
}

[Serializable]
public class AIDialogueLineData
{
    public string speaker; // "NPC", "Player", or exact existing ActorSO name
    public string text;
}

[Serializable]
public class AIDialogueOptionData
{
    public string optionText;
    public string nextNodeId;
}

public static class AIQuestSampleProvider
{
    public const string SampleJson = @"{
  ""quest"": {
    ""questId"": ""ember_watch_01"",
    ""questName"": ""Clear the Torch Scouts"",
    ""questLevel"": 1,
    ""description"": ""Defeat 2 Torch Goblins prowling near the bridge and report back to Elder Maren."",
    ""targetMonsterId"": ""Torch Goblin"",
    ""requiredAmount"": 2,
    ""expReward"": 30,
    ""rewardItems"": [
      { ""itemName"": ""Steak"", ""amount"": 1 }
    ],
    ""objectives"": []
  },
  ""npc"": {
    ""mode"": ""spawnNew"",
    ""existingNpcName"": """",
    ""name"": ""Elder Maren"",
    ""pawnColor"": ""Blue"",
    ""defaultState"": ""Idle"",
    ""spawnZone"": ""Island_1"",
    ""useCoordinates"": false,
    ""spawnX"": 0,
    ""spawnY"": 0
  },
  ""dialogueNodes"": [
    {
      ""id"": ""offer_root"",
      ""role"": ""Offer"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Traveler! Torch Goblins have been creeping closer to camp all morning."" },
        { ""speaker"": ""Player"", ""text"": ""How many are out there?"" },
        { ""speaker"": ""NPC"", ""text"": ""Take down 2 Torch Goblins and I will spare a fresh Steak for your pack."" }
      ],
      ""options"": [
        { ""optionText"": ""I will handle them."", ""nextNodeId"": ""offer_accept"" },
        { ""optionText"": ""Not right now."", ""nextNodeId"": ""offer_decline"" }
      ]
    },
    {
      ""id"": ""offer_accept"",
      ""role"": ""OfferAccept"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Good luck out there. Come back to me once 2 Torch Goblins are dealt with."" }
      ],
      ""options"": []
    },
    {
      ""id"": ""offer_decline"",
      ""role"": ""OfferDecline"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Understood. Find me here if you change your mind."" }
      ],
      ""options"": []
    },
    {
      ""id"": ""in_progress"",
      ""role"": ""InProgress"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Still hunting those Torch Goblins? Stay sharp near the cliffs."" }
      ],
      ""options"": []
    },
    {
      ""id"": ""turn_in"",
      ""role"": ""TurnIn"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Well fought! The path is much safer now. Take your reward."" }
      ],
      ""options"": []
    },
    {
      ""id"": ""post_complete"",
      ""role"": ""PostComplete"",
      ""lines"": [
        { ""speaker"": ""NPC"", ""text"": ""Thanks again for clearing out those Torch Goblins, warrior."" }
      ],
      ""options"": []
    }
  ]
}";
}
