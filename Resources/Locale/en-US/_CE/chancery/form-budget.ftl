ce-form-salaries-name = Department salaries
ce-form-salaries-description = Sets the salary of every person of a department, the head included. Whatever is left of the funding is shared equally between them.
ce-form-salaries-requirements-department = Certification of the head of the department, or two thirds of the department staff if there is no head.
ce-form-salaries-paper =
    {"[head=2]SALARY DISTRIBUTION[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Department:[/bold] "}{ $department }
    ────────────────────────────
    { $salaries }
    ────────────────────────────
    I ask to set the stated salaries.
    ────────────────────────────
    {"[italic]Signatures of the department:[/italic]"}
ce-form-salaries-approved-title = Approved: { $form }
ce-form-salaries-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    At the request of { $requester }, the salaries of the { $department } department are set:
    { $salaries }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-salaries-rejected-title = Denied: { $form }
ce-form-salaries-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
