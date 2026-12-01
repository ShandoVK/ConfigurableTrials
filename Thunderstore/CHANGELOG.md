## 0.7.80
![version](https://tenor.com/view/silly-silly-cat-stupid-cat-stupid-eat-gif-12751740550936574689)

## 0.7.8
- Changed starting timer to 240s (4 minutes) to match vanilla's new starting timer<br>
For those that have a config prior to the Nov 30th update, you'll need to edit the startingTimer to reflect the change (or delete & regen config, either works)<br>
<img src="https://raw.githubusercontent.com/ShandoVK/ConfigurableTrials/refs/heads/main/Images/defaultTimer.png" alt="1.5.1 timer" width="100%"><br>

- Blacklisted all the hexes that effectively do nothing to hinder the player within a trial.<br>
be evil

## 0.7.77
- Hotfix to the trial start selector method to prevent it from bricking scrappers & making other selector windows offensively tiny<br>
oops

## 0.7.7
- Added method to expand items displayed for the selector at the start of a trial<br>
This should help trying to find items for those doing trials much later in a run. (speaking from experience)

- Remove hexes from the selector at the start of a trial

## 0.7.6
- Actually added Void Lunar tier this time

## 0.7.5
- Added different reward modes for items you get for finishing a trial<br>
Changed it as I found the vanilla way to be too deterministic. I changed it to be more alike Void Potentials but this can reverted or set to be completely random, like a chest reward.

- Added ability to give yourself hexes at the start of the trial.<br>
Made this for those that may have found some trials to be a bit too easy and/or want a bit more variety to the trials.

## 0.7.1
- Added food tier and Void Lunar tier to the item selector (this tier is from [BubbetsItems](https://thunderstore.io/c/riskofrain2/p/Bubbet/BubbetsItems/))<br>
This is just a safeguard for any other mod that adds food-tier items that doesn't have the CanBeRental tag.

## 0.7.0
- Added ability to edit the starting items given for trials<br>
This feature also supports modded items, some of the configured defaults account for this

- Added support for modded items from your inventory to bring into trials, similar to the vanilla 5 item selector<br>
This is mostly just a bandaid fix until more mods that add items append the CanBeRental tag to itemDef

## 0.6.0
- Added toggle for leftover time from Soulbound Threshold to add to the trial timer

- Removed experimental Umbra survivor feature<br>
As fun as this idea was, it was a nightmare to balance and I have no clue how to do so

## 0.5.0
- First release