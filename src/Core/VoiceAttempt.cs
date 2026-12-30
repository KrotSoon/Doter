// One explicit pet-click owns at most one start dispatch, even if its ACK is
// missing. A new attempt requires closing this context and clicking again.
internal sealed class VoiceAttempt {
 internal enum Phase { Idle, Pending, Active, Conflict, Error, Unavailable, Cancelled, Closed }
 internal Phase State {get;private set;}
 internal bool Issued{get;private set;}
 internal bool Terminal{get{return State==Phase.Conflict||State==Phase.Error||State==Phase.Unavailable||State==Phase.Cancelled||State==Phase.Closed;}}
 internal bool CanEndLocal{get{return Issued&&!Terminal&&State==Phase.Active;}}
 internal bool TryBegin(bool wanted,bool active,bool canStart){
  if(Terminal||Issued||!wanted||active||!canStart)return false;
  Issued=true;State=Phase.Pending;return true;
 }
 internal void Observe(bool packed,bool active,string failure){
  if(Terminal)return;
  if(failure=="conflict"){State=Phase.Conflict;return;}
  if(failure=="error"){State=Phase.Error;return;}
  if(active&&!Issued){State=Phase.Conflict;return;}
  if(packed&&Issued)State=Phase.Active;
 }
 internal void Ack(bool accepted,string failure){
  if(Terminal)return;
  if(failure=="conflict")State=Phase.Conflict;
  else if(failure=="error")State=Phase.Error;
  else if(!accepted)State=Phase.Unavailable;
 }
 internal void RouteChanged(){if(Issued&&!Terminal)State=Phase.Unavailable;}
 internal void Timeout(){if(!Terminal)State=Phase.Unavailable;}
 internal void Cancel(){if(!Terminal)State=Phase.Cancelled;}
 internal void Close(){State=Phase.Closed;}
}
