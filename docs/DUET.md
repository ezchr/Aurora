# How Duet works

Duet is an automatic estimate, so some lines may show up under the wrong singer.

![Settings, with the Duet scene at the bottom](settings.png)

## Steps

1. **Finding the singers.** For songs credited to two or more artists, Aureola looks up the song in Deezer's public catalog to get each singer's name and photo.
2. **Learning each voice.** It downloads up to five 30-second previews of each artist's solo songs from Deezer (or Apple, if Deezer has too few), turns them into a voice profile, which is a list of numbers, and deletes the clips.
3. **Matching each line.** The lyrics and their timing come from LRCLIB. While the song plays, Aureola separates the vocals from the music and compares each line with those profiles. In automatic mode, a line can change sides once while it is being sung, if the match is clear.

## What to expect

- The first play is the least accurate. Lines it has already heard are remembered for next time.
- Similar voices, two people singing at once, backing vocals, very short lines and badly timed lyrics can all confuse it.
- Songs without timed lyrics can't be matched, and a group credited under one name counts as one voice.
- To fix a line, open **Quién canta…** in the **Escenas** tab. In **A mano** (manual) mode, nothing moves on its own.

In our own tests on 30-second clips of 11 real duets, it placed 71 of 72 lines on the right side. In 48 simulated duets, most of them with similar voices, it got 97% right. Those figures count each line after it has been heard in full; full songs may do worse.

## Privacy

Audio is analyzed on your PC. It is never uploaded or saved. Aureola listens to your music app, not the microphone; if Windows can't isolate that app, it uses all of the PC's sound output. Only song details (artist, title and length) are sent to LRCLIB, Deezer and Apple. Voice profiles, photos and results stay in the app's data folder.

## Credits

Names, photos, previews and lyrics belong to their owners. Aureola is not affiliated with or endorsed by the artists, Deezer, Apple, LRCLIB or Spotify.
