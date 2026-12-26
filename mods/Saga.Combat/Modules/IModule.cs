using BepInEx.Configuration;
using HarmonyLib;

namespace Saga.Combat.Modules;

internal interface IModule
{
    string Name { get; }
    ConfigEntry<bool> Enabled { get; }
    void Init(Harmony harmony, ConfigFile config);
    void Shutdown();
}

internal abstract class Module : IModule
{
    public abstract string Name { get; }
    public ConfigEntry<bool> Enabled { get; private set; }
    private ConfigFile config;

    public virtual void Init(Harmony harmony, ConfigFile file)
    {
        config = file;
        Enabled = Bind("Enabled", true, "Включить этот модуль.");
    }

    protected ConfigEntry<T> Bind<T>(string key, T value, string description, AcceptableValueBase range = null)
        => config.Bind(Name, key, value, new ConfigDescription(description, range,
            new ConfigurationManagerAttributes { IsAdminOnly = true }));

    protected ConfigEntry<float> Number(string key, float value, string description, float min, float max)
        => Bind(key, value, description, new AcceptableValueRange<float>(min, max));

    public abstract void Tick();
    public abstract void Shutdown();
}
