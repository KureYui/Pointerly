using State = Pointerly.Windows.Settings;

namespace Pointerly;

// The UI owns the requested state. Only one worker may talk to Windows at a time.
sealed class SettingsSession(State original, Func<State> read, Action<State,State,bool> update)
{
    public State Original {get;}=original;
    public State Saved {get;private set;}=original;
    public State Applied {get;private set;}=original;
    public State Target {get;private set;}=original;
    public bool Pending=>Target!=Saved || Target!=Applied;
    public string? Error {get;private set;}
    long changedAt,lastPreview;
    bool immediate;

    public void Request(State next,bool commit,long now)
    {
        Target=next;
        changedAt=now;
        immediate=commit;
        Error=null;
    }
    public bool Ready(long now)=>Pending && (immediate || now-changedAt>=400 ||
        (Target!=Applied && now-lastPreview>=(Target.Size!=Applied.Size?125:30)));

    public async Task Step(long now,bool flush=false)
    {
        if(!Pending)return;
        var next=Target;
        var applied=Applied;
        var saved=Saved;
        bool persist=flush || immediate || now-changedAt>=400;
        lastPreview=now;
        try
        {
            await Task.Run(()=>{
                if(read()!=applied)throw new InvalidOperationException("系统配置已变化，请刷新后再调整");
                bool writing=false;
                try
                {
                    // A drag back to the original value must also undo the live preview.
                    if(applied!=next)update(applied,next,false);
                    if(persist && saved!=next)
                    {
                        writing=true;
                        update(saved,next,true);
                    }
                    if(read()!=next)throw new InvalidOperationException("Windows 返回的设置与目标不符");
                }
                catch(Exception failure)
                {
                    try
                    {
                        if(writing)update(next,saved,true);
                        var current=read();
                        if(current!=saved)update(current,saved,false);
                        if(read()!=saved)throw new InvalidOperationException("回读结果不一致");
                    }
                    catch(Exception restore){throw new IOException($"{failure.Message}。回退失败 {restore.Message}",failure);}
                    throw;
                }
            });
            Applied=next;
            if(persist)Saved=next;
        }
        catch(Exception e)
        {
            Error=e.Message;
            try{Applied=Saved=Target=read();}
            catch{Applied=Target=Saved;}
        }
    }
}
