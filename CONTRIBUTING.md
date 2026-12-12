# Contributing

## Стратегія гілок
- `main` захищена: зміни тільки через Pull Request, обов'язковий успішний CI (`Restore and build`).
- Робота йде в короткій робочій гілці (наприклад, `lab/devops-workflow` або `dev/<тема>`), яка відгалужується від актуального `main`.
- Після squash-злиття робоча гілка синхронізується з `main`: `git fetch`, `git reset --hard origin/main`.
- Пряме push у `main` заборонене, force push заборонений.

## Коміти
Формат: `type(scope): опис KEY`, де KEY - ключ задачі Jira.
Типи: `feat`, `fix`, `docs`, `ci`, `refactor`, `test`, `chore`.
Приклад: `fix(admin): update movie admin page POK-29`

## Pull Request
- У назві PR є ключ(і) задач Jira: `POK-29 update admin pages`.
- PR зливається тільки через Squash and merge після зеленого CI.
- Усі коментарі в PR розв'язані.

## Зв'язок з Jira
Ключ задачі в комітах і назві PR автоматично рухає задачу:
- коміт -> In Progress (з To Do)
- відкритий PR -> Code Review
- злитий PR -> Ready for QA
- далі вручну: In QA -> Done

## Деплой
Після злиття в `main` застосунок автоматично розгортається на staging, після чого QA перевіряє задачу.