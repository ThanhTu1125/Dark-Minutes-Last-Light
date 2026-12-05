using UnityEngine;

[CreateAssetMenu(fileName = "SoundLibrary_Alpha", menuName = "DarkMinutes/Sound Library")]
public class SoundLibrarySO : ScriptableObject
{
    [Header("Âm lượng Chung")]
    [Range(0f, 1f)] public float masterVolume = 0.85f;
    [Range(0f, 1f)] public float sfxVolume = 0.80f;

    [Header("SFX Clips (Để trống sẽ dùng Procedural AudioClip.Create)")]
    public AudioClip shoot;
    public AudioClip reloadStart;
    public AudioClip reloadComplete;
    public AudioClip hit;
    public AudioClip critHit;
    public AudioClip kill;
    public AudioClip levelUp;
    public AudioClip playerHurt;
    public AudioClip playerHeal;
    public AudioClip bossSpawn;
    public AudioClip victory;
    public AudioClip gameOver;

    public AudioClip GetClip(SoundEffectId id)
    {
        return id switch
        {
            SoundEffectId.Shoot => shoot,
            SoundEffectId.ReloadStart => reloadStart,
            SoundEffectId.ReloadComplete => reloadComplete,
            SoundEffectId.Hit => hit,
            SoundEffectId.CritHit => critHit,
            SoundEffectId.Kill => kill,
            SoundEffectId.LevelUp => levelUp,
            SoundEffectId.PlayerHurt => playerHurt,
            SoundEffectId.PlayerHeal => playerHeal,
            SoundEffectId.BossSpawn => bossSpawn,
            SoundEffectId.Victory => victory,
            SoundEffectId.GameOver => gameOver,
            _ => null
        };
    }
}
