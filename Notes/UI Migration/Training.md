# Astronauts and Training windows

Feature checklist for porting the Astronauts and Training tabs of the RP-1 window and the pages they open. Taken from the
IMGUI code in `Source/RP0/UI/TrainingGUI.cs` (view), with the logic in `Source/RP0/Crew/CrewHandler.cs` and
`Source/RP0/Crew/TrainingCourse.cs`.

## Where it shows

- Tabs "Astronauts" and "Training" of the RP-1 window, in every game mode. Scenes: Space Center, Editor, Flight.
- Pages without a tab button: New course (from Training), Naut (from Astronauts). The player goes back with a tab
  button.

In the new UI the tabs are in the Crew window (`CrewView`), also in the Tracking Station.

## Crew list (Astronauts tab and New course page)

- [x] Crew of type Crew that are available; the Astronauts tab also lists crew in flight.
- [x] Columns: trait letter and level, name, Training, Completes, Retires NET. Scrolling list 505 wide, 420 high on
      the Astronauts tab and 305 on the New course page.
- [x] Name: on the Astronauts tab a button that opens the Naut page; on the New course page a toggle that adds the naut
      to the course or removes them, only when `CrewHandler.CanChooseForCourse`; otherwise plain text.
- [x] Training and Completes, by `CrewHandler.GetTrainingState`:

| State | Training | Completes |
|---|---|---|
| Training | course name | end of the course |
| Queued | (queued) | when the course is expected to start |
| InFlight | (in-flight) | (n/a) |
| Inactive | (inactive) | return to duty |
| Free | (free) | (n/a) |

- [x] Retires NET: the date, "(n/a)" when retirement is off, "(unknown)" when the naut has no retirement time.
- [x] Buttons at the end of the row:
      - Training: "X" that cancels the whole course when it needs more than one student
        (`TrainingCourse.CancelsWhenStudentLeaves`), or takes only this naut out; and a KAC alarm button for the end of
        the course (`CrewHandler.CreateCourseFinishAlarm`).
      - Queued: "X" that cancels the queued course.
      - Inactive: KAC alarm button for the return to duty (`CrewHandler.CreateReturnToDutyAlarm`).
- [x] Every "X" asks first:
      - remove: "Remove from Training?", the naut loses the retirement benefit (`CrewHandler.RemoveStudentFromCourse`);
      - cancel: "Cancel Training?", lists the students (`CrewHandler.CancelCourse`);
      - cancel queued: "Cancel Queued Training?", lists the crew (`CrewHandler.CancelQueuedCourse`).

## Training tab

- [x] One button per course template the player can start (`CrewHandler.GetSelectableTemplates`), tooltip with the
      parts the course covers.
- [x] Locked by the Astronaut Complex level (`TrainingTemplate.IsLockedByAC`): salmon text, tooltip "Requires level N
      AC." before the parts.
- [x] Course for a part still being researched: yellow text.
- [x] Toggle "Show all possible trainings": also lists courses of parts already researched.
- [x] A button opens the New course page with a new, empty course.

## New course page

- [x] Course name, description.
- [x] Salmon warning when the Astronaut Complex level is too low, with the level needed.
- [x] Yellow note "Tech for this part is still being researched" for such courses.
- [x] Crew list (above).
- [x] "N remaining seat(s)." when the course has a seat limit; "N more naut(s) required." while below the minimum.
- [x] "Will take <duration>" and "and finish on <date>", tooltip on how the time varies for proficiency and mission
      courses.
- [x] Crew on leave (`TrainingCourse.AnyStudentOnLeave`): "Some crew are on leave. Training will start when all have
      returned, around <date>." and the finish date counts from that start (`GetProjectedStartUT`).
- [x] "Retirement increase (avg): <duration>" when retirement is on and the course has students.
- [x] "Start Training", or "Queue Training" with crew on leave, when `TrainingCourse.CanStart`
      (`CrewHandler.StartOrQueueCourse`). Back to the Astronauts tab once it started or queued.
- [x] The course's training rate follows changes while the page is open (`OnKctRecalculateBuildRates`).

## Naut page

- [x] Name, trait and level.
- [x] "Retires NET <date>" when retirement is on; "Retires NLT <date>" when there is a latest retirement time.
- [x] Running course: "Training for <course> until <date>", or "Training paused - purchase the required part to resume"
      when the course lost its template; "Cancel" or "Remove" button as in the crew list.
- [x] Training history (`CrewHandler.GetTrainingString`).

## Not in the IMGUI version, to consider in the port

- Localization: every text is hardcoded English.
- Queued courses aren't shown on the Naut page.
