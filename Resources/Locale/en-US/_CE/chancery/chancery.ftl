# Texts are styled as chancery documents: heading, dividers, fields, signature.
# The test form "Petition" is removed together with the hiring forms.

ce-accounting-desk-slot-name = Paper
ce-accounting-desk-back = Back to forms
ce-accounting-desk-requires = Required:
ce-accounting-desk-choose = Choose a form
ce-accounting-desk-none = —
ce-accounting-desk-send = Send the request to the Empire
ce-accounting-desk-empty = The slot is empty. Place a clean sheet of paper in it.
ce-accounting-desk-signed = The form is signed. Its settings are locked and cannot be changed.
ce-accounting-desk-cert-title = Required signatures
ce-accounting-desk-cert-hint = Take the sheet out of the desk, sign it with a pen and place it back.
ce-accounting-desk-cert-ok = Enough signatures have been collected.
ce-accounting-desk-cert-fail = Not enough signatures have been collected: the request will be refused.

ce-cert-signer-sender = personal signature of the applicant
ce-cert-signer-unchosen = personal signature of the resident named in the form (no resident chosen)
ce-cert-signer-resident = personal signature: { $name }
ce-cert-all = all of the following are required:
ce-cert-any = any of the following is enough:
ce-cert-threshold = { $group }: { $have } of { $need } required signatures (total { $total })
ce-cert-threshold-empty = { $group }: nobody to sign

ce-chancery-sent = The request has been sent to the Imperial Chancery.
ce-chancery-no-record = You are not in the register of residents, the request cannot be sent.

ce-chancery-not-by-form-title = Refusal: request not accepted for consideration
ce-chancery-not-by-form-text =
    {"[head=2]REFUSAL[/head]"}
    ────────────────────────────
    {"[bold]Applicant:[/bold] "}{ $requester }
    ────────────────────────────
    The request was not drawn up in the established form and is not accepted for consideration.
    Repeat the application on the approved form.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}

ce-chancery-reason-signatures = not enough personal signatures
ce-chancery-reason-unknown-form = the form is not recognized by the chancery
ce-chancery-reason-bad-sum = the sum is not valid
ce-chancery-reason-no-resident = the resident was not found or cannot receive the payment

ce-form-value-empty = not specified

ce-form-category-staff = Staff
ce-form-category-finance = Finance
ce-form-category-power = Power
ce-form-category-medicine = Medicine

ce-form-field-resident = Resident
ce-form-field-job = Job
ce-form-field-sum = Sum

ce-form-petition-description = A petition to pay money to a resident from the treasury. The money is delivered to the resident by mail as coins.
ce-form-petition-requirements = Personal signature of the applicant.
ce-form-petition-name = Petition
ce-form-petition-paper =
    {"[head=2]PETITION[/head]"}
    ────────────────────────────
    {"[bold]To:[/bold] "}Imperial Chancery
    {"[bold]In favor of:[/bold] "}{ $resident }
    {"[bold]Sum:[/bold] "}{ $sum }
    ────────────────────────────
    I ask to pay the stated sum to the named person.
    ────────────────────────────
    {"[italic]Personal signature of the petitioner:[/italic]"}
ce-form-petition-approved-title = Approved: { $form }
ce-form-petition-approved-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=green]APPROVED[/color]"}
    ────────────────────────────
    The sum { $sum } has been paid in favor of { $resident }.
    The payment has been delivered by mail.
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
ce-form-petition-rejected-title = Denied: { $form }
ce-form-petition-rejected-text =
    {"[head=2]NOTICE[/head]"}
    ────────────────────────────
    {"[bold]Request:[/bold] "}{ $form }
    {"[bold]Applicant:[/bold] "}{ $requester }
    {"[bold]Decision:[/bold] [color=red]DENIED[/color]"}
    ────────────────────────────
    {"[bold]Reason:[/bold] "}{ $reason }
    ────────────────────────────
    {"[italic]Imperial Chancery[/italic]"}
