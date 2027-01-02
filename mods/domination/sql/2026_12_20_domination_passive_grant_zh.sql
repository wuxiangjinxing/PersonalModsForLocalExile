-- Domination / 支配: Chinese display name and description for the passive-granted skill.
-- Runs after 2026_12_20_domination_passive_grant.sql, which installed the English text.

UPDATE "ActiveSkills" SET
    "DisplayedName" = '支配',
    "Description" = '对敌人施放一道支配之波，使目标被标记一段时间。被标记的敌人死亡时，其尸体将被消耗，复活为一个与被杀怪物同种的永久仆从，保留其词缀、名字词缀和稀有度。最多只能同时拥有一个此类仆从，传奇敌人也可以被支配。'
WHERE "_row" = 1515;
