using Euchre.Logic.Helpers;

namespace Euchre.Logic.Interfaces;

public interface IDataManager
{
    IGameStateManager LoadGameState();
    void SaveGameState(IGameStateManager gameStateManager);
}