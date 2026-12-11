# CashWorld: Galaxy Raid. Admin Settings

Every setting the admin section needs to control, with its current default and where it lives in the Unity code.
The live game must read these from the server. The Unity values are the local test copies.

## 1. Odds

| Setting | Default | Range | Where in code | Notes |
|---|---|---|---|---|
| Chance level | 4 | 1 to 26 | `GalaxyRaidRules.ChanceLevel` | Return to house = 98.5% minus 0.5% per level above 1. Level 4 = 97%. |
| Return to house (RTP) | 97% at level 4 | 80% to 99% | `GalaxyRaidRules.Rtp` | Derived from chance level. |

## 2. House cap mode

| Setting | Default | Options | Where in code |
|---|---|---|---|
| House cap mode | Fixed | Fixed, ScaleWithPlay, Unlimited | `PayoutLimits.Mode` |

Mode decides the per-player cap, the house caps, and whether pacing applies.

| Mode | Per-player daily cap | House daily cap | House weekly cap | Pacing |
|---|---|---|---|---|
| Fixed | $500 | $1,000 | $3,000 | On |
| ScaleWithPlay | $1,000 | budget = wagers x RTP, maximum $5,000 | budget = wagers x RTP, maximum $15,000 | On |
| Unlimited | $5,000 | none | none | Off |

## 3. Player and house limits

| Setting | Default | Where in code | Notes |
|---|---|---|---|
| Player daily cap, Fixed | $500 | `PayoutLimits.PlayerDailyCapFixedCents` | |
| Player daily cap, ScaleWithPlay | $1,000 | `PayoutLimits.PlayerDailyCapScaledCents` | |
| Player daily cap, Unlimited | $5,000 | `PayoutLimits.PlayerDailyCapUnlimitedCents` | |
| House daily cap, Fixed | $1,000 | `PayoutLimits.HouseDailyCapCents` | |
| House weekly cap, Fixed | $3,000 | `PayoutLimits.HouseWeeklyCapCents` | |
| Scaled daily maximum | $5,000 | `PayoutLimits.ScaledDailyMaxCents` | |
| Scaled weekly maximum | $15,000 | `PayoutLimits.ScaledWeeklyMaxCents` | $15,000 is an assumption (3x the daily maximum). Confirm. |
| Scaled budget floor | $50 | `PayoutLimits.MinScaledBudgetCents` | Lets the first bets of a day pay out. |
| Weekly reserve share | 80% | `PayoutLimits.WeeklyReserveShare` | Monday to Friday the house pays at most this share of the weekly cap. Saturday and Sunday use the full cap. |

## 4. Pacing (even spread across the day)

| Setting | Default | Where in code | Notes |
|---|---|---|---|
| Headroom above straight-line pace | 10% | `PayoutLimits.PaceMultiplier` | |
| Grace amount | $25 | `PayoutLimits.PaceMultiplier` | Added to the allowed pace. |
| Odds floor when ahead of pace | 25% | `PayoutLimits.PaceMultiplier` | Odds never drop below this share. |
| Weekday daily target | weekly cap / 5, up to the daily cap | `PayoutLimits.DailyTargetCents` | Pace uses this target. |

## 5. Payouts

| Setting | Default | Where in code | Notes |
|---|---|---|---|
| Max paid per shot right away | $200 | `GalaxyRaidRules.MaxPayoutPerShotCents` | The rest is queued. |
| Queue release time | 20 seconds | `GalaxyRaidRules.PayoutReleaseSeconds` | |
| Per-catch cap | $500 | `GalaxyRaidRules.MaxPayoutPerCatchCents` | Applies in every mode. |
| Big-win banner threshold | $50 | `GameManager.BigWinCents` | |
| Bet ladder | $0.10 to $100 | `GalaxyRaidRules.BetLadder` | |

## 6. Disclosure text (shown to players)

| Text | Where in code | Notes |
|---|---|---|
| Redeem-page notice | `PayoutLimits.RedeemNotice` | Generated from the active mode. |
| Front-of-game policy | `PayoutLimits.FrontPolicy` | Generated from the active mode. |
| Limit banner | `GameManager.ShowCongratulations` | Shows the per-player cap for the active mode. |

## 7. Still to confirm

1. Scaled weekly maximum ($15,000). It is an assumption, not a number you gave.
2. Whether the pacing headroom (10%) and grace ($25) should be editable in the admin, or fixed.
3. Who can change settings, and whether changes take effect immediately or at the start of the next Eastern day.

## Time rules

- Days reset at midnight America/New_York.
- Weeks start Monday.
- Weekend (Saturday and Sunday) uses the full weekly cap.
