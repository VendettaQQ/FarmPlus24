# Публикация проекта в Git

Репозиторий не публиковался автоматически: для этого нужен твой GitHub/GitLab-аккаунт и доступ к нему. Локальный проект уже содержит README, исходники диаграмм и документацию.

## Создание репозитория

Открой терминал в корневой папке `FarmPlus24` и выполни:

```powershell
git init
git add .
git commit -m "Initial FarmPlus24 WPF project"
git branch -M main
```

Создай пустой репозиторий на GitHub или GitLab, затем привяжи его (замени URL на свой):

```powershell
git remote add origin https://github.com/<your-account>/FarmPlus24.git
git push -u origin main
```

## Как вести понятную историю изменений

Для дальнейшей самостоятельной разработки делай отдельные коммиты по завершённым этапам:

1. `Add product art and case artwork` — добавлены PNG и обновлены заглушки.
2. `Expand case catalogue` — добавлены новые кейсы и их награды.
3. `Improve pharmacy catalogue` — уточнён каталог и правила резервирования.
4. `Update documentation and test results` — обновлены диаграммы, README и контрольный прогон.

Не добавляй в Git локальные данные пользователей из `%LOCALAPPDATA%\FarmPlus24\farmplus-data.json`; этот путь находится вне папки проекта и не должен публиковаться.
