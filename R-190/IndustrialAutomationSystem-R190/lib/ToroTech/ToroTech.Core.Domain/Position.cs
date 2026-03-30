using System.Collections.Generic;
using System.Linq;

namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Axis-configurable position model. Supports 3-axis (XYZ) to N-axis.
    /// </summary>
    public class Position
    {
        public string Name { get; set; }
        public Dictionary<string, double> Axes { get; set; }
        public string PositionType { get; set; }

        public Position()
        {
            Axes = new Dictionary<string, double>();
        }

        public Position(string name, Dictionary<string, double> axes, string positionType = null)
        {
            Name = name;
            Axes = axes ?? new Dictionary<string, double>();
            PositionType = positionType;
        }

        /// <summary>
        /// Create a 3-axis XYZ position.
        /// </summary>
        public static Position FromXyz(string name, double x, double y, double z)
        {
            return new Position(name, new Dictionary<string, double>
            {
                { "X", x }, { "Y", y }, { "Z", z }
            });
        }

        /// <summary>
        /// Create a 6-DOF position (X, Y, Z, RX, RY, RZ).
        /// </summary>
        public static Position From6Dof(string name, double x, double y, double z, double rx, double ry, double rz)
        {
            return new Position(name, new Dictionary<string, double>
            {
                { "X", x }, { "Y", y }, { "Z", z },
                { "RX", rx }, { "RY", ry }, { "RZ", rz }
            });
        }

        public double GetAxis(string axisName)
        {
            if (Axes.TryGetValue(axisName, out var value))
                return value;
            return 0.0;
        }

        public void SetAxis(string axisName, double value)
        {
            Axes[axisName] = value;
        }

        public int AxisCount => Axes.Count;

        public Position Clone()
        {
            return new Position(Name, new Dictionary<string, double>(Axes), PositionType);
        }
    }
}
