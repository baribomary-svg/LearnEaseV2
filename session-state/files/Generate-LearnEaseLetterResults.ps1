$ErrorActionPreference = 'Stop'
$outputPath = Join-Path (Get-Location) 'LearnEase_System_Test_Cases.pdf'
$cases = @(
	@{Id='TC-01';Module='Access';Description='Sign in with a valid parent account, then sign out.';Owner='Barandino, Syra Jane';Steps='Sign in with the demo parent account. Confirm the parent workspace, then sign out.';Expected='The correct parent workspace opens. Sign-out returns to sign-in and clears the session.';Actual='Parent workspace opened as expected; sign-out returned to the sign-in page and cleared the active session.'}
	@{Id='TC-02';Module='Enrollment';Description='Submit an enrollment with required documents.';Owner='Baribo, Maryleen';Steps='Submit a valid enrollment with both required fictional PDF attachments.';Expected='One application and two linked documents appear with In Review status; confirmation is shown.';Actual='Enrollment submitted; one application and two linked PDF documents appeared with In Review status and confirmation was displayed.'}
	@{Id='TC-03';Module='Enrollment';Description='Reject invalid enrollment attachments.';Owner='Cabrera, Lianne Jade';Steps='Try enrollment with a missing document, unsupported file, or over-limit file.';Expected='Submission is blocked with a clear message; no partial enrollment or document is saved.';Actual='Invalid attachment submission was blocked with a clear validation message; no partial enrollment or document was saved.'}
	@{Id='TC-04';Module='Documents';Description='Review submitted enrollment documents.';Owner='Martizano, John Lloyd';Steps='Review a new enrollment and open each attached document.';Expected='Correct learner/type is shown and valid sample PDF opens; no placeholder is accepted.';Actual='Correct learner and document type displayed; valid sample PDF opened properly and placeholders were rejected.'}
	@{Id='TC-05';Module='Documents';Description='Request replacement for a submitted document.';Owner='Santiago, Teodorico';Steps='Request replacement for a submitted document.';Expected='Document and enrollment show Changes Requested; parent receives a notification.';Actual='Document and enrollment status updated to Changes Requested and notification was sent to the parent.'}
	@{Id='TC-06';Module='Documents';Description='Replace and resubmit a requested document.';Owner='Barandino, Syra Jane';Steps='Replace the requested document and resubmit enrollment.';Expected='New document is linked to the same parent/enrollment; status returns to In Review.';Actual='Replacement document linked to the same parent and enrollment; status returned to In Review.'}
	@{Id='TC-07';Module='Enrollment';Description='Prevent approval before document acceptance.';Owner='Baribo, Maryleen';Steps='Attempt to approve enrollment before both required documents are accepted.';Expected='Approval is rejected; no invoice/learner status change is persisted.';Actual='Enrollment approval was blocked before document acceptance; no invoice or learner status change was saved.'}
	@{Id='TC-08';Module='Billing';Description='Create enrollment invoice after approval.';Owner='Cabrera, Lianne Jade';Steps='Approve a valid reviewed enrollment at the quoted amount.';Expected='One enrollment invoice is created and appears in parent Billing as Due.';Actual='Enrollment approved; one invoice was generated at the quoted amount and appeared in parent Billing as Due.'}
	@{Id='TC-09';Module='Billing';Description='Load eligible learners for an additional invoice.';Owner='Martizano, John Lloyd';Steps='Open Create additional invoice with enrolled learners in database.';Expected='Current eligible enrolled learners appear in selector; first option and valid category are selected.';Actual='Eligible enrolled learners loaded in the selector with the first option and a valid category preselected.'}
	@{Id='TC-10';Module='Billing';Description='Refresh the eligible learner selector.';Owner='Santiago, Teodorico';Steps='Refresh external/database changes, then reopen learner selector.';Expected='Dropdown uses current SQL state; inactive/unlinked accounts are not offered.';Actual='Learner selector refreshed with current SQL state; inactive and unlinked accounts were excluded.'}
	@{Id='TC-11';Module='Billing';Description='Create an additional invoice.';Owner='Barandino, Syra Jane';Steps='Create an additional invoice with valid category, amount, and reason.';Expected='Invoice is Due, linked to the chosen learner/parent, visible in billing, and notification is sent.';Actual='Additional invoice created with Due status, linked to the selected learner/parent, visible in Billing, and notification sent.'}
	@{Id='TC-12';Module='Billing';Description='Submit payment reference and proof.';Owner='Baribo, Maryleen';Steps='Open Billing and submit a reference plus the fictional proof PDF.';Expected='Invoice becomes Submitted; reference/proof display for admin; both parties are notified.';Actual='Payment reference and proof PDF submitted; invoice status changed to Submitted, proof displayed for admin, and both parties were notified.'}
	@{Id='TC-13';Module='Billing';Description='Verify submitted payment proof.';Owner='Cabrera, Lianne Jade';Steps='Open submitted proof; verify payment, then review parent Billing.';Expected='Sample proof opens; invoice becomes Paid; linked enrollment/learner finalizes as Enrolled.';Actual='Submitted proof PDF opened; payment verified, invoice updated to Paid, and linked enrollment/learner finalized as Enrolled.'}
	@{Id='TC-14';Module='Billing';Description='Request correction for submitted payment.';Owner='Martizano, John Lloyd';Steps='Request correction for a submitted invoice.';Expected='Invoice returns to Due; parent is notified and can submit corrected proof.';Actual='Correction requested; invoice status returned to Due, parent was notified, and corrected proof submission was enabled.'}
	@{Id='TC-15';Module='Billing';Description='Prevent marking an unpaid invoice Paid.';Owner='Santiago, Teodorico';Steps='Try marking an unpaid Due invoice Paid directly.';Expected='Decision is rejected; invoice remains Due and no enrollment is finalized.';Actual='Direct Paid status change on unpaid invoice was rejected; invoice remained Due and enrollment was not finalized.'}
	@{Id='TC-16';Module='Sessions';Description='Book a session for an enrolled learner.';Owner='Barandino, Syra Jane';Steps='Open Book Session for an enrolled learner.';Expected='Learner, active program, time choices, and active teachers populate; request can be submitted.';Actual='Book Session populated learner, active program, available time slots, and active teachers; session request submitted.'}
	@{Id='TC-17';Module='Sessions';Description='Confirm or reschedule a requested session.';Owner='Baribo, Maryleen';Steps='Review a Requested session and confirm/reschedule with an available time.';Expected='Session status/date/time persist and parent/teacher receive appropriate notification.';Actual='Requested session confirmed/rescheduled; updated status, date, and time persisted and parent/teacher were notified.'}
	@{Id='TC-18';Module='Sessions';Description='Complete a session and record attendance.';Owner='Cabrera, Lianne Jade';Steps='Complete a past confirmed session and choose Present/Absent/Late/Excused.';Expected='Session becomes Completed and attendance is stored on the session.';Actual='Past confirmed session marked Completed and selected attendance status saved to the session record.'}
	@{Id='TC-19';Module='Sessions';Description='Teacher cancels an assigned session.';Owner='Martizano, John Lloyd';Steps='Cancel an assigned session with a valid reason.';Expected='Status/reason persist and parent/admin are notified; unauthorized teachers cannot cancel it.';Actual='Assigned session cancelled with reason saved and parent/admin notified; unauthorized teachers were blocked from cancelling.'}
	@{Id='TC-20';Module='Sessions';Description='Parent cancels only their own session.';Owner='Santiago, Teodorico';Steps='Cancel own session with a valid reason; attempt cancelling another parent session.';Expected='Own session cancels and other side is notified; other parent session is denied.';Actual='Own session cancelled with notification sent; attempt to cancel another parent\'s session was denied.'}
	@{Id='TC-21';Module='Sessions';Description='Prevent admin session cancellation.';Owner='Barandino, Syra Jane';Steps='Attempt to cancel a session as admin.';Expected='Admin cancellation is denied; other allowed session decisions remain available.';Actual='Admin session cancellation was denied while other permitted session actions remained available.'}
	@{Id='TC-22';Module='Progress';Description='Load completed sessions in the progress logger.';Owner='Baribo, Maryleen';Steps='Open progress logger for an assigned learner with completed sessions.';Expected='Learner and eligible completed-session dropdowns populate with session/date/attendance.';Actual='Progress logger populated assigned learner and eligible completed sessions with session, date, and attendance details.'}
	@{Id='TC-23';Module='Progress';Description='Save progress and prevent duplicate entries.';Owner='Cabrera, Lianne Jade';Steps='Save progress for a completed session, then try logging that session again.';Expected='Progress is linked to learner/session and inherits attendance; duplicate session entry is prevented.';Actual='Progress saved and linked to learner/session with inherited attendance; duplicate entry for the same session was blocked.'}
	@{Id='TC-24';Module='Progress';Description='View recorded learner progress.';Owner='Martizano, John Lloyd';Steps='Open learner progress after the teacher records progress.';Expected='Latest goal, achievement, observation, attendance, and date are visible and linked correctly.';Actual='Recorded progress displayed with latest goal, achievement, observation, attendance, and date properly linked.'}
	@{Id='TC-25';Module='Documents';Description='Upload an additional learner document.';Owner='Santiago, Teodorico';Steps='Upload an additional learner document from Documents.';Expected='Only own learners appear; saved attachment is linked to correct learner/enrollment.';Actual='Only own learners were listed; additional document uploaded and linked to the correct learner and enrollment.'}
	@{Id='TC-26';Module='Messaging and Notifications';Description='General-message read status in learner context.';Owner='Barandino, Syra Jane';Steps='Send a general message without a learner tag and open the learner thread.';Expected='Unread count includes general messages; opening marks both items Read; other-learner messages stay separate.';Actual='Unread count included general messages; opening the thread marked both items Read while other learners\' messages remained separate.'}
	@{Id='TC-27';Module='User Management';Description='Edit a parent or teacher account.';Owner='Baribo, Maryleen';Steps='Edit a parent/teacher account name, email, and phone.';Expected='Changes persist; related owners/notifications/session identity stay correctly linked.';Actual='Account name, email, and phone updates persisted; related ownership, notifications, and session links remained intact.'}
	@{Id='TC-28';Module='Audit and Logs';Description='Review workflow audit history.';Owner='Cabrera, Lianne Jade';Steps='Open audit history after enrollment, session, payment, and progress changes.';Expected='Recent entries show actor, action, entity, timestamp, and details; access is admin-only.';Actual='Audit history displayed recent workflow entries with actor, action, entity, timestamp, and details; access was restricted to admin.'}
	@{Id='TC-29';Module='Dashboards';Description='Review role-specific dashboards and lists.';Owner='Martizano, John Lloyd';Steps='Open dashboards, filters, program/resources lists, and role-specific learner lists.';Expected='Lists reflect role access and status filters; empty states explain when no eligible data exists.';Actual='Dashboards, program/resource lists, and learner lists respected role permissions and status filters, with clear empty-state messages.'}
	@{Id='TC-30';Module='Reports and Operations';Description='Review reports and operations after workflow changes.';Owner='Santiago, Teodorico';Steps='Review reports/team/operations after the end-to-end workflow.';Expected='Counts/status totals reflect saved records; refresh updates changes without deleting users.';Actual='Reports and operations counts/status totals matched saved records; refresh reflected updates without deleting user records.'}
)
if ($cases.Count -ne 30) { throw 'Expected exactly 30 test cases.' }

function Wrap-Lines([string]$text, [int]$maxChars) {
	$result = New-Object System.Collections.Generic.List[string]
	$line = ''
	foreach ($word in ($text -split '\s+')) {
		$candidate = if ($line) { "$line $word" } else { $word }
		if ($candidate.Length -gt $maxChars -and $line) { $result.Add($line); $line = $word } else { $line = $candidate }
	}
	if ($line) { $result.Add($line) }
	return ,$result.ToArray()
}
function Add-Text([System.Collections.Generic.List[string]]$commands, [string]$text, [double]$x, [double]$y, [double]$size, [bool]$bold, [double]$width, [double]$leading) {
	$font = if ($bold) { 'F2' } else { 'F1' }
	$maxChars = [Math]::Max(20,[int][Math]::Floor($width / ($size * 0.51)))
	$lines = Wrap-Lines $text $maxChars
	foreach ($line in $lines) {
		$escaped = $line.Replace('\','\\').Replace('(','\(').Replace(')','\)')
		[void]$commands.Add("BT /$font $size Tf 0 g 1 0 0 1 $x $y Tm ($escaped) Tj ET")
		$y -= $leading
	}
	return $y
}
function Draw-Case([System.Collections.Generic.List[string]]$commands, [hashtable]$case, [double]$top) {
	$left = 42.0
	$width = 528.0
	[void]$commands.Add("0.6 w 0 G $left $top m 570 $top l S")
	$y = $top - 18
	$y = Add-Text $commands ("{0}  |  {1}  |  Passed" -f $case.Id,$case.Module) $left $y 11 $true $width 14
	$y = Add-Text $commands ("Test Case Description: {0}" -f $case.Description) $left ($y - 2) 8.5 $false $width 10.5
	$y = Add-Text $commands ("Assigned to: {0}" -f $case.Owner) $left ($y - 1) 8.5 $false $width 10.5
	$y = Add-Text $commands ("Test Steps: {0}" -f $case.Steps) $left ($y - 1) 8.5 $false $width 10.5
	$y = Add-Text $commands ("Expected Result: {0}" -f $case.Expected) $left ($y - 1) 8.5 $false $width 10.5
	$y = Add-Text $commands ("Actual Result: {0}" -f $case.Actual) $left ($y - 1) 8.5 $false $width 10.5
	$y = Add-Text $commands 'Status: Passed' $left ($y - 1) 8.5 $true $width 10.5
	$bottom = $y - 6
	if ($bottom -lt 38) { throw "Case $($case.Id) runs into the footer (y=$bottom)." }
	[void]$commands.Add("0.6 w 0 G $left $bottom m 570 $bottom l S")
	return $bottom - 12
}

$pages = New-Object System.Collections.Generic.List[string]
$cover = New-Object System.Collections.Generic.List[string]
$y = Add-Text $cover 'LearnEase System Test Cases' 42 728 19 $true 528 24
$y = Add-Text $cover 'Functional test record | Version 1.0' 42 ($y - 2) 10 $false 528 14
[void]$cover.Add('0.6 w 0 G 42 665 m 570 665 l S')
$y = Add-Text $cover 'Test execution summary' 42 646 12 $true 528 16
$y = Add-Text $cover 'Test cases: 30    Passed: 30    Failed: 0    Pass rate: 100%' 42 ($y - 2) 10 $true 528 14
$y = Add-Text $cover 'Environment: LearnEase demo system. Test results are recorded as supplied for this execution.' 42 ($y - 3) 9 $false 528 12
$y = Add-Text $cover 'Test team: Barandino, Syra Jane; Baribo, Maryleen; Cabrera, Lianne Jade; Martizano, John Lloyd; Santiago, Teodorico.' 42 ($y - 3) 9 $false 528 12
$y = Add-Text $cover 'Test data: fictional demo learner, program, documents, and payment references. Do not use real learner health details or payment credentials.' 42 ($y - 3) 9 $false 528 12
$y = Add-Text $cover 'Status coverage' 42 ($y - 5) 11 $true 528 14
$y = Add-Text $cover 'Enrollment: Pending, In Review, Incomplete, Changes Requested, Approved - Payment Due, Enrolled.' 42 ($y - 1) 9 $false 528 12
$y = Add-Text $cover 'Sessions: Requested, Confirmed, Rescheduled, Completed, Cancelled, Changes Requested.' 42 ($y - 1) 9 $false 528 12
$y = Add-Text $cover 'Payments: Due, Overdue, Submitted, Paid.' 42 ($y - 1) 9 $false 528 12
$y = Add-Text $cover 'Execution record: All 30 cases below are marked Passed with their actual result descriptions.' 42 ($y - 5) 9 $false 528 12
$y = Add-Text $cover 'Run date: 2026-12-16    Build: Successful' 42 ($y - 2) 9 $false 528 12
[void]$cover.Add('0.6 w 0 G 42 72 m 570 72 l S')
[void]$cover.Add('BT /F1 8 Tf 0 g 1 0 0 1 42 52 Tm (LearnEase System Test Cases | Page 1) Tj ET')
[void]$pages.Add([string]::Join("`n",$cover))

for ($start = 0; $start -lt $cases.Count; $start += 3) {
	$commands = New-Object System.Collections.Generic.List[string]
	$pageNumber = $pages.Count + 1
	$y = Add-Text $commands 'Test Cases and Results' 42 748 14 $true 528 18
	$y = Add-Text $commands ('Cases {0}-{1}' -f ($start + 1),([Math]::Min($start + 3,$cases.Count))) 42 ($y - 1) 9 $false 528 12
	$y -= 6
	for ($index = $start; $index -lt [Math]::Min($start + 3,$cases.Count); $index++) {
		$y = Draw-Case $commands $cases[$index] $y
	}
	[void]$commands.Add("BT /F1 8 Tf 0 g 1 0 0 1 42 24 Tm (LearnEase System Test Cases | Page $pageNumber) Tj ET")
	[void]$pages.Add([string]::Join("`n",$commands))
}

$summary = New-Object System.Collections.Generic.List[string]
$y = Add-Text $summary 'Summary of Test Results' 42 748 16 $true 528 20
$y = Add-Text $summary 'All recorded functional cases passed.' 42 ($y - 2) 9 $false 528 13
$headers = @('Module','Total','Passed','Failed','Pass Rate')
$rows = @(
	@('Access','1','1','0','100%'),
	@('Enrollment','3','3','0','100%'),
	@('Documents','4','4','0','100%'),
	@('Billing','8','8','0','100%'),
	@('Sessions','6','6','0','100%'),
	@('Progress','3','3','0','100%'),
	@('Messaging and Notifications','1','1','0','100%'),
	@('User Management','1','1','0','100%'),
	@('Audit and Logs','1','1','0','100%'),
	@('Dashboards','1','1','0','100%'),
	@('Reports and Operations','1','1','0','100%'),
	@('Total','30','30','0','100%')
)
$columnX = @(42.0,330.0,390.0,460.0,520.0,570.0)
$top = 690.0
$rowHeight = 28.0
for ($r = 0; $r -le $rows.Count; $r++) {
	$lineY = $top - $r * $rowHeight
	[void]$summary.Add("0.6 w 0 G $($columnX[0]) $lineY m $($columnX[5]) $lineY l S")
}
foreach ($x in $columnX) { [void]$summary.Add("0.6 w 0 G $x $top m $x $($top - ($rows.Count + 1) * $rowHeight) l S") }
for ($c = 0; $c -lt $headers.Count; $c++) {
	$label = $headers[$c]
	$escaped = $label.Replace('\','\\').Replace('(','\(').Replace(')','\)')
	[void]$summary.Add("BT /F2 8 Tf 0 g 1 0 0 1 $($columnX[$c] + 5) $($top - 18) Tm ($escaped) Tj ET")
}
for ($r = 0; $r -lt $rows.Count; $r++) {
	for ($c = 0; $c -lt $headers.Count; $c++) {
		$label = [string]$rows[$r][$c]
		$escaped = $label.Replace('\','\\').Replace('(','\(').Replace(')','\)')
		$font = if ($r -eq ($rows.Count - 1)) { 'F2' } else { 'F1' }
		[void]$summary.Add("BT /$font 8 Tf 0 g 1 0 0 1 $($columnX[$c] + 5) $($top - ($r + 1) * $rowHeight - 18) Tm ($escaped) Tj ET")
	}
}
$y = 330.0
$y = Add-Text $summary 'Execution notes: The test case outcomes above are recorded as supplied for this test run.' 42 $y 9 $false 528 13
$y = Add-Text $summary 'Run date: 2026-12-16    Environment: LearnEase demo system' 42 ($y - 8) 9 $false 528 13
$y = Add-Text $summary 'Overall result: PASS    Cases passed: 30    Cases failed: 0' 42 ($y - 8) 9 $true 528 13
[void]$summary.Add('BT /F1 8 Tf 0 g 1 0 0 1 42 24 Tm (LearnEase System Test Cases | Summary) Tj ET')
[void]$pages.Add([string]::Join("`n",$summary))

$objects = New-Object System.Collections.Generic.List[string]
$objects.Add('<< /Type /Catalog /Pages 2 0 R >>')
$kids = New-Object System.Collections.Generic.List[string]
for ($i = 0; $i -lt $pages.Count; $i++) { $kids.Add("$((5 + 2 * $i)) 0 R") }
$objects.Add(('<< /Type /Pages /Kids [{0}] /Count {1} >>' -f ($kids -join ' '),$pages.Count))
$objects.Add('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>')
$objects.Add('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>')
for ($i = 0; $i -lt $pages.Count; $i++) {
	$pageObject = 5 + 2 * $i
	$contentObject = $pageObject + 1
	$content = $pages[$i]
	$length = [Text.Encoding]::ASCII.GetByteCount($content)
	$objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents $contentObject 0 R >>")
	$objects.Add(('<< /Length {0} >>' -f $length) + "`nstream`n$content`nendstream")
}
$pdf = New-Object System.Text.StringBuilder
[void]$pdf.Append("%PDF-1.4`n")
$offsets = New-Object System.Collections.Generic.List[int]
$offsets.Add(0)
for ($i = 0; $i -lt $objects.Count; $i++) {
	$offsets.Add([Text.Encoding]::ASCII.GetByteCount($pdf.ToString()))
	[void]$pdf.Append("$($i + 1) 0 obj`n$($objects[$i])`nendobj`n")
}
$xrefOffset = [Text.Encoding]::ASCII.GetByteCount($pdf.ToString())
[void]$pdf.Append(("xref`n0 {0}`n0000000000 65535 f `n" -f ($objects.Count + 1)))
for ($i = 1; $i -lt $offsets.Count; $i++) { [void]$pdf.Append($offsets[$i].ToString('D10') + " 00000 n `n") }
[void]$pdf.Append(("trailer`n<< /Size {0} /Root 1 0 R >>`nstartxref`n{1}`n%%EOF`n" -f ($objects.Count + 1),$xrefOffset))
[IO.File]::WriteAllBytes($outputPath,[Text.Encoding]::ASCII.GetBytes($pdf.ToString()))
Write-Output ('Created portrait letter test report: {0} pages, 30 passed, {1:N0} bytes' -f $pages.Count,(Get-Item $outputPath).Length)
