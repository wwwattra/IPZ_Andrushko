using System;
using System.Collections.Generic;

namespace StudentRating.Common
{
    /// <summary>Академічна група.</summary>
    public class Group
    {
        private int id;
        private string name;

        public int Id { get { return id; } set { id = value; } }
        public string Name { get { return name; } set { name = value; } }

        public override string ToString() { return name; }
    }

    /// <summary>Навчальна дисципліна з кількістю кредитів ЄКТС.</summary>
    public class Subject
    {
        private int id;
        private string name;
        private double credits;

        public int Id { get { return id; } set { id = value; } }
        public string Name { get { return name; } set { name = value; } }
        public double Credits { get { return credits; } set { credits = value; } }

        public override string ToString() { return name; }
    }

    /// <summary>Студент.</summary>
    public class Student
    {
        private int id;
        private string lastName;
        private string firstName;
        private int groupId;
        private string groupName;
        private string email;

        public int Id { get { return id; } set { id = value; } }
        public string LastName { get { return lastName; } set { lastName = value; } }
        public string FirstName { get { return firstName; } set { firstName = value; } }
        public int GroupId { get { return groupId; } set { groupId = value; } }
        public string GroupName { get { return groupName; } set { groupName = value; } }
        public string Email { get { return email; } set { email = value; } }

        public string FullName { get { return lastName + " " + firstName; } }
    }

    /// <summary>Оцінка студента з дисципліни (0..100).</summary>
    public class Grade
    {
        private int id;
        private int studentId;
        private int subjectId;
        private string subjectName;
        private double credits;
        private int score;
        private DateTime date;

        public int Id { get { return id; } set { id = value; } }
        public int StudentId { get { return studentId; } set { studentId = value; } }
        public int SubjectId { get { return subjectId; } set { subjectId = value; } }
        public string SubjectName { get { return subjectName; } set { subjectName = value; } }
        public double Credits { get { return credits; } set { credits = value; } }
        public int Score { get { return score; } set { score = value; } }
        /// <summary>JSON передає дату в UTC - переводимо назад у місцевий час.</summary>
        public DateTime Date
        {
            get { return date; }
            set { date = value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value; }
        }

        /// <summary>Оцінка за шкалою ECTS.</summary>
        public string Ects { get { return RatingMath.ToEcts(score); } }
    }

    /// <summary>Рядок рейтингу.</summary>
    public class RatingRow
    {
        private int place;
        private int studentId;
        private string fullName;
        private string groupName;
        private double rating;
        private int gradesCount;
        private int minScore;

        public int Place { get { return place; } set { place = value; } }
        public int StudentId { get { return studentId; } set { studentId = value; } }
        public string FullName { get { return fullName; } set { fullName = value; } }
        public string GroupName { get { return groupName; } set { groupName = value; } }
        public double Rating { get { return rating; } set { rating = value; } }
        public int GradesCount { get { return gradesCount; } set { gradesCount = value; } }
        public int MinScore { get { return minScore; } set { minScore = value; } }

        public string Ects { get { return RatingMath.ToEcts((int)Math.Round(rating)); } }
        /// <summary>Має право на стипендію: немає оцінок нижче 60 і рейтинг не менше 75.</summary>
        public bool Scholarship { get { return gradesCount > 0 && minScore >= 60 && rating >= 75; } }
    }

    /// <summary>Загальна статистика системи.</summary>
    public class Stats
    {
        private int students;
        private int groups;
        private int subjects;
        private int grades;
        private double averageRating;

        public int Students { get { return students; } set { students = value; } }
        public int Groups { get { return groups; } set { groups = value; } }
        public int Subjects { get { return subjects; } set { subjects = value; } }
        public int Grades { get { return grades; } set { grades = value; } }
        public double AverageRating { get { return averageRating; } set { averageRating = value; } }
    }

    /// <summary>Розрахунок рейтингу.</summary>
    public static class RatingMath
    {
        /// <summary>Рейтинг = середнє зважене балів за кредитами.</summary>
        public static double Weighted(IList<Grade> grades)
        {
            double sum = 0, credits = 0;
            foreach (Grade g in grades)
            {
                sum += g.Score * g.Credits;
                credits += g.Credits;
            }
            if (credits <= 0) return 0;
            return Math.Round(sum / credits, 2);
        }

        public static string ToEcts(int score)
        {
            if (score >= 90) return "A";
            if (score >= 82) return "B";
            if (score >= 74) return "C";
            if (score >= 64) return "D";
            if (score >= 60) return "E";
            if (score >= 35) return "FX";
            return "F";
        }
    }
}
