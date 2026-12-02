ce-form-appoint-governor-name = Назначение губернатора
ce-form-appoint-governor-description = Ставит жителя на пустое место губернатора. Работает, только пока в городе нет губернатора.
ce-form-appoint-governor-requirements-candidate = Личная подпись кандидата.
ce-form-appoint-governor-requirements-support = Больше половины жителей города либо две трети совета глав.
ce-form-appoint-governor-paper =
    {"[head=2]НАЗНАЧЕНИЕ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]Кандидат:[/bold] "}{ $candidate }
    ────────────────────────────
    Прошу назначить названное лицо на пустое место губернатора.
    ────────────────────────────
    {"[italic]Подписи кандидата и города:[/italic]"}
ce-form-appoint-governor-approved-title = Одобрено: { $form }
ce-form-appoint-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Согласно запросу от { $requester }, { $candidate } назначен губернатором.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-appoint-governor-rejected-title = Отказано: { $form }
ce-form-appoint-governor-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-overthrow-governor-name = Снятие губернатора
ce-form-overthrow-governor-description = Снимает губернатора, он становится безработным. Можно назвать преемника, иначе место останется пустым и его займёт первый, кто войдёт в раунд из лобби.
ce-form-overthrow-governor-requirements-support = Больше половины жителей города (губернатор в счёт не входит) либо две трети совета глав.
ce-form-overthrow-governor-requirements-successor = Личная подпись преемника, если он назван.
ce-form-overthrow-governor-paper =
    {"[head=2]СНЯТИЕ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Прошу снять действующего губернатора и сделать его безработным.
    ────────────────────────────
    {"[italic]Подписи города и преемника:[/italic]"}
ce-form-overthrow-governor-approved-title = Одобрено: { $form }
ce-form-overthrow-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Согласно запросу от { $requester }, губернатор снят с места. Преемник: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-overthrow-governor-rejected-title = Отказано: { $form }
ce-form-overthrow-governor-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}

ce-form-transfer-governor-name = Передача должности губернатора
ce-form-transfer-governor-description = Губернатор отдаёт место преемнику и становится безработным.
ce-form-transfer-governor-requirements-governor = Личная подпись губернатора.
ce-form-transfer-governor-requirements-successor = Личная подпись преемника.
ce-form-transfer-governor-paper =
    {"[head=2]ПЕРЕДАЧА ДОЛЖНОСТИ ГУБЕРНАТОРА[/head]"}
    ────────────────────────────
    {"[bold]Кому:[/bold] "}Имперская канцелярия
    {"[bold]Преемник:[/bold] "}{ $successor }
    ────────────────────────────
    Передаю своё место названному лицу и становлюсь безработным.
    ────────────────────────────
    {"[italic]Подписи губернатора и преемника:[/italic]"}
ce-form-transfer-governor-approved-title = Одобрено: { $form }
ce-form-transfer-governor-approved-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=green]ОДОБРЕНО[/color]"}
    ────────────────────────────
    Согласно запросу от { $requester }, должность губернатора передана: { $successor }.
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
ce-form-transfer-governor-rejected-title = Отказано: { $form }
ce-form-transfer-governor-rejected-text =
    {"[head=2]УВЕДОМЛЕНИЕ[/head]"}
    ────────────────────────────
    {"[bold]Запрос:[/bold] "}{ $form }
    {"[bold]Заявитель:[/bold] "}{ $requester }
    {"[bold]Решение:[/bold] [color=red]ОТКАЗАНО[/color]"}
    ────────────────────────────
    {"[bold]Основание:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Имперская канцелярия[/italic]"}
