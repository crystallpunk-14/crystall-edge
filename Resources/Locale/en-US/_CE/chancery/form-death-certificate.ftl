ce-resident-dead-title = Dead

ce-chancery-dead-letter-title = You were declared dead
ce-chancery-dead-letter-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    ────────────────────────────
    { $name }, you were declared dead. If you are reading this letter anyway, send the chancery a personally signed form and we will review your status.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-form-death-name = Death certificate
ce-form-death-description = Declares a resident dead: they lose the job, the salary and the right to sign, and their place is freed. The chancery does not check whether they are really dead.
ce-form-death-requirements-ordinary = For an ordinary employee or an unemployed: the signature of any employee of the Hospital.
ce-form-death-requirements-head = For a head of a department: the signature of the Warden or of two thirds of the Hospital staff.
ce-form-death-requirements-governor = For the governor: the same as for a head, and also the approval of two thirds of the council of the heads.
ce-form-death-paper =
    {"[head=2]DEATH CERTIFICATE[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]Deceased:[/bold] "}{ $resident }
    ────────────────────────────
    We certify the death of the resident named above.
    ────────────────────────────
    {"[italic]Signatures of the Hospital staff and, for the governor, of the council of the heads:[/italic]"}
ce-form-death-approved-title = Approved: { $form }
ce-form-death-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    As requested by { $requester }, { $resident } is declared dead and loses their job.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-death-rejected-title = Denied: { $form }
ce-form-death-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Date:[/bold] "}{ $date }
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
