import type { LessonInfo } from "$lib/shared/shared.svelte";
import type {
  TimetableDetailedResponse,
  TimetableModule,
} from "$lib/types/db_raw_types";
import type { RawLesson } from "$lib/types/modules";
export function getTimetable(
  acadYear: string,
  semesterNo: number,
  timetables: TimetableDetailedResponse[],
): TimetableDetailedResponse[] {
  const timetable = timetables.filter(
    (x) => x.academicYear == acadYear && x.semester == semesterNo,
  );

  return timetable.length === 0 ? [] : timetable;
}

export function removeModEntry(
  timetable: TimetableDetailedResponse[],
  acadYear: string,
  semesterNo: number,
  id: string,
  moduleCode: string,
): TimetableDetailedResponse[] {
  const findTimetableCopy = timetable.filter(
    (x) => x.id == id && x.academicYear == acadYear && x.semester == semesterNo,
  )[0];
  for (let index = findTimetableCopy.metaData.length - 1; index >= 0; index--) {
    const element = findTimetableCopy.metaData[index];
    if (element.moduleCode == moduleCode) {
      findTimetableCopy.metaData.splice(index, 1);
    }
  }

  return timetable;
}

export function modifyModEntry(
  timetable: TimetableDetailedResponse[],
  acadYear: string,
  semesterNo: number,
  id: string,
  moduleCode: string,
  lessonType: string,
  newlessonNo: string,
  userState: LessonInfo,
): TimetableDetailedResponse[] {
  if (
    moduleCode != userState.moduleCode ||
    lessonType != userState.lessonType
  ) {
    return timetable;
  }
  const findTimetableCopy = timetable.filter(
    (x) => x.id == id && x.academicYear == acadYear && x.semester == semesterNo,
  )[0];
  const lessonRef = findTimetableCopy.metaData.find(
    (x) =>
      x.lessonType == userState.lessonType &&
      x.moduleCode == userState.moduleCode &&
      x.lessonNo == userState.classNo,
  )!;

  lessonRef.lessonNo = newlessonNo;

  return timetable;
}

export function checkModAlreadyAdded(
  timetable: TimetableDetailedResponse[],
  acadYear: string,
  semesterNo: number,
  id: string | null,
  moduleCode: string,
): boolean {
  if (id === null) return false;
  const findTimetableCopy = timetable.filter(
    (x) => x.id == id && x.academicYear == acadYear && x.semester == semesterNo,
  );

  if (findTimetableCopy.length == 0) return false;

  return (
    findTimetableCopy[0].metaData.findIndex(
      (x) => x.moduleCode == moduleCode,
    ) !== -1
  );
}

export async function createModEntry(
  timetable: TimetableDetailedResponse[],
  acadYear: string,
  semesterNo: number,
  id: string,
  moduleCode: string,
  rawLesson: RawLesson[],
  user_colour: string,
): Promise<TimetableDetailedResponse[]> {
  const findTimetableCopy = timetable.filter(
    (x) => x.id == id && x.academicYear == acadYear && x.semester == semesterNo,
  );
  const lessonDataRef: TimetableModule[] = [];

  const lessonTypes = Object.groupBy(rawLesson, (x) => x.lessonType);
  const assigned_color = user_colour;
  for (const lessonType in lessonTypes) {
    const lesson = lessonTypes[lessonType]![0];
    lessonDataRef.push({
      lessonNo: lesson.classNo,
      lessonType: lesson.lessonType,
      moduleCode: moduleCode,
      colour: assigned_color,
    });
  }

  if (findTimetableCopy.length == 0) {
    // timetable[0].LessonData = lessonDataRef;
  } else {
    findTimetableCopy[0].metaData.push(...lessonDataRef);
  }

  return timetable;
}
