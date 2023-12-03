using UnityEngine;
using UnityEngine.UI;

namespace Decel
{
    public class CalendarManager : MonoBehaviour
    {
        public enum DateWeekDayName
        {
            MON, TUE, WED, THR, FRI, SAT, SUN
        }
        public DateWeekDayName dateWeekDay;
        [SerializeField] private CalenderItem[] calendarItems;

        //5 positions 6 to have it repeating
        //position shifting of boxes
        //116, 51

        private void Start()
        {
            calendarItems = GetComponentsInChildren<CalenderItem>(true);
            InitalizeCalendarDates();
        }

        private void InitalizeCalendarDates()
        {
            var date = SavesManager.Instance.saveData.date;
            for (int i = 0; i < calendarItems.Length; i++)
            {
                if (i == 0)
                {
                    if (date == 1)
                    {
                        calendarItems[i].numberText.text = "";
                        calendarItems[i].dateText.text = "";
                        continue;
                    }
                    else
                    {
                        calendarItems[i].numberText.text = date.ToString();
                        calendarItems[i].dateText.text = GetWeekDate(date).ToString();
                    }
                }
                else if (i == 1)
                {
                    calendarItems[i].numberText.text = date.ToString();
                    calendarItems[i].dateText.text = GetWeekDate(date).ToString();
                }
                else if (i == 2)
                {
                    calendarItems[i].numberText.text = date.ToString();
                    calendarItems[i].dateText.text = GetWeekDate(date).ToString();
                }
                else if (i == 3)
                {
                    calendarItems[i].numberText.text = date.ToString();
                    calendarItems[i].dateText.text = GetWeekDate(date).ToString();
                }

                date++;
            }
        }

        public void ChangeDay()
        {
            SavesManager.Instance.saveData.date += 1;

            //changeDayOfWeek
            //dateWeekDay = (DateWeekDayName)GetWeekDate();
        }

        private string GetWeekDate(int date)
        {
            int weekDay = ((date - 1) % 7) + (int)dateWeekDay;
            if (weekDay > 6)
            {
                weekDay -= 7;
            }
            return ((DateWeekDayName)weekDay).ToString();
        }
    }
}
