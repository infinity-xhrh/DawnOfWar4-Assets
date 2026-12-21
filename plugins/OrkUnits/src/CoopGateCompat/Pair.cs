namespace CoopGateCompat;

// The two modules form one session. Always attempt both cleanups, even after partial setup.
internal sealed class Pair
{
    internal bool Active {get;private set;}
    bool failed;
    internal void Begin(bool allowed,Action start,Action stopCart,Action stopMork)
    {
        Stop(stopCart,stopMork);
        if(!allowed)return;
        if(failed)throw new InvalidOperationException("Previous registration failed. Restart required.");
        Active=true;
        try{start();}
        catch{
            failed=true;
            Stop(stopCart,stopMork);
            throw;
        }
    }
    internal void Stop(Action stopCart,Action stopMork)
    {
        if(!Active)return;
        Active=false;
        try{try{stopCart();}finally{stopMork();}}
        catch{failed=true;throw;}
    }
}
