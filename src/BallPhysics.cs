using System;
using System.Drawing;
namespace Notewll
{
    // Gravity, inelastic wall/floor collisions, air drag and rolling friction in desktop pixels.
    sealed class BallPhysics
    {
        internal PointF Position, Velocity;
        internal bool Settled;
        internal bool Sticky; // no gravity: travel in the thrown direction and stop on the first edge touched
        internal float GravityMultiplier=1, Restitution=.52f, RollingFriction=1, AirDrag=.16f;
        internal void Configure(string appearance,string gravity)
        {
            var profile=BallCatalog.Profile(appearance);
            GravityMultiplier=BallCatalog.Gravity(gravity); Restitution=profile.Bounce; RollingFriction=profile.Friction;
            AirDrag=.16f*(.156f/profile.Mass)*(float)Math.Pow(profile.PhysicalDiameter/.072f,2);
        }
        internal void Reset(PointF position, PointF velocity) { Position=position; Velocity=velocity; Settled=false; }
        // A gentle release in sticky mode still has to reach a wall: head for the nearest edge instead.
        internal void AimAtNearestEdge(Rectangle area, Size size, float scale)
        {
            if(Math.Sqrt(Velocity.X*Velocity.X+Velocity.Y*Velocity.Y)>=350*scale) return;
            float left=Position.X-area.Left, right=area.Right-size.Width-Position.X, top=Position.Y-area.Top, bottom=area.Bottom-size.Height-Position.Y;
            float nearest=Math.Min(Math.Min(left,right),Math.Min(top,bottom)), speed=1400*scale;
            Velocity=nearest==left ? new PointF(-speed,0) : nearest==right ? new PointF(speed,0) : nearest==top ? new PointF(0,-speed) : new PointF(0,speed);
        }
        internal void Step(Rectangle area, Size size, float seconds, float scale)
        {
            int steps=Math.Max(1,(int)Math.Ceiling(Math.Min(.05f,Math.Max(0,seconds))*240));
            float dt=Math.Min(.05f,Math.Max(0,seconds))/steps;
            float floor=area.Bottom-size.Height, right=area.Right-size.Width;
            if(Sticky)
            {
                for(int i=0;i<steps && !Settled;i++)
                {
                    Position.X+=Velocity.X*dt; Position.Y+=Velocity.Y*dt;
                    if(Position.X<=area.Left || Position.X>=right || Position.Y<=area.Top || Position.Y>=floor)
                    {
                        Position.X=Math.Max(area.Left,Math.Min(right,Position.X)); Position.Y=Math.Max(area.Top,Math.Min(floor,Position.Y));
                        Velocity=PointF.Empty; Settled=true;
                    }
                }
                return;
            }
            for(int i=0;i<steps;i++)
            {
                bool grounded=Position.Y>=floor-.01f && Math.Abs(Velocity.Y)<1;
                if (!grounded) Velocity.Y+=1800*GravityMultiplier*scale*dt;
                Velocity.X*=(float)Math.Exp(-AirDrag*dt);
                if (grounded)
                {
                    float friction=650*RollingFriction*GravityMultiplier*scale*dt;
                    Velocity.X=Math.Sign(Velocity.X)*Math.Max(0,Math.Abs(Velocity.X)-friction);
                }
                Position.X+=Velocity.X*dt; Position.Y+=Velocity.Y*dt;
                if(Position.X<area.Left) { Position.X=area.Left; Velocity.X=Math.Abs(Velocity.X)*Restitution; }
                if(Position.X>right) { Position.X=right; Velocity.X=-Math.Abs(Velocity.X)*Restitution; }
                if(Position.Y<area.Top) { Position.Y=area.Top; Velocity.Y=Math.Abs(Velocity.Y)*Restitution; }
                if(Position.Y>=floor)
                {
                    Position.Y=floor;
                    if(Velocity.Y>0) { Velocity.Y=Velocity.Y<85*scale*(float)Math.Sqrt(GravityMultiplier) ? 0 : -Velocity.Y*Restitution; Velocity.X*=.86f; }
                }
            }
            Settled=Position.Y>=floor-.01f && Math.Abs(Velocity.Y)<1 && Math.Abs(Velocity.X)<3*scale;
            if(Settled) { Position.Y=floor; Velocity=PointF.Empty; }
        }
    }
}
