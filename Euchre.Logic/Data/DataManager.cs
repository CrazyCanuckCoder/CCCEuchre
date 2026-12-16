using Euchre.Logic.Components;
using Euchre.Logic.Enums;
using Euchre.Logic.Helpers;
using Euchre.Logic.Interfaces;
using System.IO;

namespace Euchre.Logic.Data;

public class DataManager : IDataManager
{
    /// <summary>
    /// The name of the file where game data is saved and loaded from.
    /// </summary>
    internal const string FILE_NAME = "GameData.xml";
    private readonly Lock _lockObject = new();

    /// <summary>
    /// Saves the information in the provided game state manager to an XML file.
    /// </summary>
    /// <param name="gameStateManager">The object containing the game's state.</param>
    /// <exception cref="ArgumentException"></exception>
    public void SaveGameState(IGameStateManager gameStateManager)
    {
        lock (_lockObject)
        {
            // Validate the input parameter.

            ArgumentNullException.ThrowIfNull(gameStateManager);

            if (gameStateManager.Players is null || gameStateManager.Players.Length == 0)
            {
                throw new ArgumentException("No players exist in the game state manager.");
            }

            // Clone the game state manager to ensure that the saved data is not affected by any changes made
            //  to the original object after saving.

            var clonedGameStateManager = gameStateManager.Clone();

            GameStateDS stateDS = new();

            // Add the players and their hands to the dataset.

            foreach (var player in clonedGameStateManager.Players!)
            {
                var playerID = stateDS.Player.AddPlayerRow(player.Name, player.IsHuman, player.TeamIndex,
                    player.PlayerIndex, player.IsGoingAlone, player.AvatarNumber).PlayerID;
                foreach (var card in player.Hand)
                {
                    stateDS.Hand.AddHandRow(playerID, (int)card.Suit, (int)card.Rank);
                }
            }

            // Save the trick information to the dataset.

            foreach (var trick in clonedGameStateManager.CurrentRoundTricks)
            {
                var trickID = stateDS.Trick.AddTrickRow((int)trick.LeadSuit, (int)trick.Trump).TrickID;
                foreach (var playerCard in trick.Cards)
                {
                    var playerID = stateDS.Player.First(p => p.Name == playerCard.Key.Name).PlayerID;
                    stateDS.TrickCards.AddTrickCardsRow(trickID, playerID, (int)playerCard.Value.Suit,
                        (int)playerCard.Value.Rank);
                }
            }

            // Add the team scores to the dataset.

            for (var idx = 0; idx < clonedGameStateManager.TeamScores.Length; idx++)
            {
                stateDS.TeamScores.AddTeamScoresRow(idx, clonedGameStateManager.TeamScores[idx]);
            }

            // Add the remaining game state information to the dataset.

            stateDS.GameData.AddGameDataRow(
                clonedGameStateManager.Kitty is null ? 0 : (int)clonedGameStateManager.Kitty.Suit,
                clonedGameStateManager.Kitty is null ? 0 : (int)clonedGameStateManager.Kitty.Rank,
                clonedGameStateManager.Trump is null ? 0 : (int)clonedGameStateManager.Trump,
                clonedGameStateManager.Dealer is null ? 0 :
                    stateDS.Player.First(p => p.Name == clonedGameStateManager.Dealer.Name).PlayerID,
                clonedGameStateManager.TrumpCaller is null ? 0 :
                    stateDS.Player.First(p => p.Name == clonedGameStateManager.TrumpCaller.Name).PlayerID,
                clonedGameStateManager.AlonePlayer is null ? 0 :
                    stateDS.Player.First(p => p.Name == clonedGameStateManager.AlonePlayer.Name).PlayerID,
                clonedGameStateManager.NextTrickPlayer is null ? 0 :
                    stateDS.Player.First(p => p.Name == clonedGameStateManager.NextTrickPlayer.Name).PlayerID,
                (int)clonedGameStateManager.LastCompletedStage,
                clonedGameStateManager.CurrentTrickNumber);

            // Save the dataset to the file.

            if (File.Exists(FILE_NAME))
            {
                File.Delete(FILE_NAME);
            }
            stateDS.WriteXml(FILE_NAME);
        }
    }


    /// <summary>
    /// Retrieves the game information from an existing game save file and creates an instance of the 
    /// GameStateManager class.
    /// </summary>
    /// <returns>An instance of the GameStateManager class based on the game save file.</returns>
    /// <exception cref="FileNotFoundException" />
    public IGameStateManager LoadGameState()
    {
        if (!File.Exists(FILE_NAME))
        {
            throw new FileNotFoundException("The game data file was not found.", FILE_NAME);
        }

        GameStateManager gameStateManager = new(this);
        GameStateDS stateDS = new();
        stateDS.ReadXml(FILE_NAME);
        var gameDataRow = stateDS.GameData.First();

        AddPlayersToGameState(gameStateManager, stateDS, gameDataRow);
        AddRemainingProperties(gameStateManager, gameDataRow);
        AddPlayedTricks(gameStateManager, stateDS);
        AddTeamScores(gameStateManager, stateDS);

        return gameStateManager;
    }

    /// <summary>
    /// Adds the players and their related information to an existing game state manager from the game save 
    /// file.
    /// </summary>
    /// <remarks>
    /// Assumes the LoadGameState method has already been called to populate the non-player related 
    /// properties of the game state manager.
    /// </remarks>
    /// <param name="gameStateManager">An existing game state manager.</param>
    private void AddPlayersToGameState(IGameStateManager gameStateManager, GameStateDS stateDS, 
        GameStateDS.GameDataRow gameDataRow)
    {
        AddPlayers(gameStateManager, stateDS);
        AddPlayerBasedProperties(gameStateManager, stateDS, gameDataRow);
    }

    /// <summary>
    /// Updates the team scores in the game state manager with the scores from the dataset.
    /// </summary>
    /// <param name="gameStateManager">The reference to the game state manager.</param>
    /// <param name="stateDS">The reference to the dataset containing the information to load.</param>
    private static void AddTeamScores(IGameStateManager gameStateManager, GameStateDS stateDS)
    {
        gameStateManager.TeamScores = new int[Constants.NUMBER_OF_TEAMS];
        foreach (var scoreRow in stateDS.TeamScores)
        {
            gameStateManager.TeamScores[scoreRow.TeamIndex] = scoreRow.TeamScore;
        }
    }

    /// <summary>
    /// Adds the properties that are not associated to a specific section of the game state manager.
    /// </summary>
    /// <param name="gameStateManager">The reference to the game state manager.</param>
    /// <param name="gameDataRow">A reference to the single row in the GameData table.</param>
    private static void AddRemainingProperties(IGameStateManager gameStateManager,
        GameStateDS.GameDataRow gameDataRow)
    {
        gameStateManager.Kitty = new Card((Suit)gameDataRow.KittySuit, (Rank)gameDataRow.KittyRank);
        gameStateManager.Trump = (Suit?)gameDataRow.TrumpSuit;
        gameStateManager.LastCompletedStage = (RoundStage)gameDataRow.LastCompletedStage;
        gameStateManager.CurrentTrickNumber = gameDataRow.CurrentTrickNumber;
    }

    /// <summary>
    /// Loads the tricks from the dataset to the game state manager.
    /// </summary>
    /// <param name="gameStateManager">The reference to the game state manager.</param>
    /// <param name="stateDS">The reference to the dataset containing the information to load.</param>
    private static void AddPlayedTricks(IGameStateManager gameStateManager, GameStateDS stateDS)
    {
        gameStateManager.ResetTricksWonByPlayers();
        gameStateManager.CurrentRoundTricks = [];
        foreach (var trickRow in stateDS.Trick)
        {
            Trick newTrick = new((Suit)trickRow.TrumpSuit);
            var foundCards = stateDS.TrickCards.Where(tc => tc.TrickID == trickRow.TrickID);
            foreach (var cardRow in foundCards)
            {
                var player = gameStateManager.Players!
                    .First(p => p.Name == stateDS.Player
                        .First(r => r.PlayerID == cardRow.PlayerID).Name);
                newTrick.AddCard(player, new Card((Suit)cardRow.Suit, (Rank)cardRow.Rank));
            }
            gameStateManager.CurrentRoundTricks.Add(newTrick);
            gameStateManager.TricksWonByPlayers[newTrick.GetWinner().PlayerIndex]++;
        }
    }

    /// <summary>
    /// Adds the data that is player related to the game state manager.
    /// </summary>
    /// <param name="gameStateManager">The reference to the game state manager.</param>
    /// <param name="stateDS">The reference to the dataset containing the information to load.</param>
    /// <param name="gameDataRow">A reference to the single row in the GameData table.</param>
    private static void AddPlayerBasedProperties(IGameStateManager gameStateManager, GameStateDS stateDS,
        GameStateDS.GameDataRow gameDataRow)
    {
        if (gameDataRow.DealerID > 0)
        {
            gameStateManager.Dealer = GetPlayerFromPlayerID(gameStateManager, stateDS,
                gameDataRow.DealerID);
        }
        if (gameDataRow.TrumpCallerID > 0)
        {
            gameStateManager.TrumpCaller = GetPlayerFromPlayerID(gameStateManager, stateDS,
                gameDataRow.TrumpCallerID);
        }
        if (gameDataRow.AlonePlayerID > 0)
        {
            gameStateManager.AlonePlayer = GetPlayerFromPlayerID(gameStateManager, stateDS,
                gameDataRow.AlonePlayerID);
        }
        if (gameDataRow.NextTrickPlayerID > 0)
        {
            gameStateManager.NextTrickPlayer = GetPlayerFromPlayerID(gameStateManager, stateDS,
                gameDataRow.NextTrickPlayerID);
        }
        gameStateManager.GoingAlone = gameStateManager.TrumpCaller != null
            && gameStateManager.TrumpCaller.IsGoingAlone;
    }

    /// <summary>
    /// Adds the players information to the game state manager.
    /// </summary>
    /// <param name="gameStateManager">The reference to the game state manager.</param>
    /// <param name="stateDS">The reference to the dataset containing the information to load.</param>
    private static void AddPlayers(IGameStateManager gameStateManager, GameStateDS stateDS)
    {
        gameStateManager.Players = new IPlayer[Constants.NUMBER_OF_PLAYERS];
        var playerIdx = 0;
        foreach (var playerRow in stateDS.Player)
        {
            gameStateManager.Players[playerIdx] = CreatePlayerFromDataRow(playerRow, gameStateManager);
            var foundCards = stateDS.Hand.Where(h => h.PlayerID == playerRow.PlayerID);
            foreach (var cardRow in foundCards)
            {
                gameStateManager.Players[playerIdx].AddCard(new Card((Suit)cardRow.Suit, (Rank)cardRow.Rank));
            }
            playerIdx++;
        }
    }

    /// <summary>
    /// Retrieves the player that matches a specified player ID.
    /// </summary>
    /// <param name="gameStateManager">The class containing the list of players.</param>
    /// <param name="stateDS">The database with the player ID.</param>
    /// <param name="playerID">The ID of the player to find.</param>
    /// <returns>A player matching the specified player ID.</returns>
    private static IPlayer GetPlayerFromPlayerID(IGameStateManager gameStateManager, GameStateDS stateDS,
        int playerID)
    {
        return gameStateManager.Players!
            .First(p => p.Name == stateDS.Player.First(r => r.PlayerID == playerID).Name);
    }

    /// <summary>
    /// Creates an instance of either the HumanPlayer or AutomatedPlayer class from the information in a row 
    /// from the Players table of the dataset.
    /// </summary>
    /// <param name="playerRow">The data row containing the information about the player.</param>
    /// <param name="gameStateManager">The instance of the game state manager for use by the AutomatedPlayer.
    /// </param>
    /// <returns>An instance of either the HumanPlayer or AutomatedPlayer class depending on information from 
    /// the data row.</returns>
    private static IPlayer CreatePlayerFromDataRow(GameStateDS.PlayerRow playerRow,
        IGameStateManager gameStateManager)
    {
        IPlayer newPlayer;

        if (playerRow.IsHuman)
        {
            newPlayer = new HumanPlayer(playerRow.Name, playerRow.TeamIndex, playerRow.PlayerIndex,
                playerRow.AvatarNumber);
        }
        else
        {
            newPlayer = new AutomatedPlayer(playerRow.Name, playerRow.TeamIndex, playerRow.PlayerIndex,
                gameStateManager, playerRow.AvatarNumber);
        }

        newPlayer.IsGoingAlone = playerRow.IsGoingAlone;

        return newPlayer;
    }
}
